#include "Routes.h"

#include <algorithm>
#include <limits>

#include "ApiError.h"
#include "Http.h"

using nlohmann::json;

namespace
{
    // Takes as long for a wrong key as for a right one, so the key can't be guessed letter by letter.
    bool SameKey(const std::string& given, const std::string& expected)
    {
        if (given.size() != expected.size())
        {
            return false;
        }

        unsigned char difference = 0;
        for (std::size_t i = 0; i < given.size(); i++)
        {
            difference |= static_cast<unsigned char>(given[i] ^ expected[i]);
        }

        return difference == 0;
    }

    int IntParam(const httplib::Request& request, const std::string& name, int fallback, int max)
    {
        try
        {
            const auto value = request.has_param(name) ? std::stoi(request.get_param_value(name)) : fallback;
            return std::clamp(value, 1, max);
        }
        catch (const std::exception&)
        {
            throw ApiError(400, "bad_request", name + " must be a number");
        }
    }

    using Handler = std::function<void(const httplib::Request&, httplib::Response&)>;

    // Experiment ids: letters, digits, - and _ (see ReadExperiments).
    const std::string ExperimentId = "([A-Za-z0-9_-]+)";

    const Experiment* FindExperiment(const App& app, const std::string& id)
    {
        for (const auto& experiment : app.content.Experiments())
        {
            if (experiment.id == id)
            {
                return &experiment;
            }
        }

        return nullptr;
    }

    std::vector<Storage::PlayerRow> AllPlayers(App& app)
    {
        return app.storage.ListPlayers(std::numeric_limits<int>::max());
    }
}

void AddDevRoutes(httplib::Server& server, App& app)
{
    // Every dev route: check the key, then run under the lock.
    const auto dev = [&app](Handler handler)
    {
        return [&app, handler](const httplib::Request& request, httplib::Response& response)
        {
            Respond(response, [&]
            {
                if (app.devKey.empty())
                {
                    throw ApiError(404, "not_found", "the dev API is off: start the server with CATCHFISH_DEV_KEY set");
                }
                if (!SameKey(request.get_header_value("X-Dev-Key"), app.devKey))
                {
                    throw ApiError(403, "forbidden", "wrong or missing X-Dev-Key");
                }

                std::lock_guard<std::mutex> lock(app.lock);
                handler(request, response);
            });
        };
    };

    // ---------- Live config: every change is checked whole and bumps the version ----------

    server.Get("/dev/config", dev([&app](const httplib::Request&, httplib::Response& response)
    {
        SendJson(response, app.content.Json());
    }));

    server.Put("/dev/config", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        app.content.Replace(JsonBody(request), Clock::now());
        SendJson(response, app.content.Json());
    }));

    server.Put("/dev/config/daily", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        auto config = app.content.Json();
        config["dailyRewards"] = JsonBody(request);
        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // Adds the quest, or replaces the one with this id.
    server.Put(R"(/dev/config/quests/(\d+))", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto id = PathId(request);
        auto quest = JsonBody(request);
        quest["id"] = id;

        auto config = app.content.Json();
        auto& quests = config["quests"];
        const auto existing = std::find_if(quests.begin(), quests.end(),
            [id](const json& each) { return each.value("id", -1LL) == id; });
        if (existing != quests.end())
        {
            *existing = quest;
        }
        else
        {
            quests.push_back(quest);
        }

        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // Refused while startingQuests, another quest's unlocksId or a home level still points at it.
    server.Delete(R"(/dev/config/quests/(\d+))", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto id = PathId(request);
        auto config = app.content.Json();
        auto& quests = config["quests"];
        const auto removed = std::remove_if(quests.begin(), quests.end(),
            [id](const json& each) { return each.value("id", -1LL) == id; });
        if (removed == quests.end())
        {
            throw ApiError(404, "not_found", "no quest " + std::to_string(id));
        }

        quests.erase(removed, quests.end());
        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // ---------- Feature flags and experiments ----------

    // Changes only the flags in the body: { "school": false } turns the school off and leaves the rest.
    server.Patch("/dev/config/features", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        auto config = app.content.Json();
        auto& features = config["features"];
        if (!features.is_object())
        {
            features = json::object();
        }

        features.merge_patch(JsonBody(request));
        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // Adds the experiment, or replaces the one with this id. Players already in it keep their variant
    // if it still exists.
    server.Put("/dev/config/experiments/" + ExperimentId, dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto id = request.matches[1].str();
        auto experiment = JsonBody(request);
        experiment["id"] = id;

        auto config = app.content.Json();
        auto& experiments = config["experiments"];
        if (!experiments.is_array())
        {
            experiments = json::array();
        }

        const auto existing = std::find_if(experiments.begin(), experiments.end(),
            [&id](const json& each) { return each.value("id", "") == id; });
        if (existing != experiments.end())
        {
            *existing = experiment;
        }
        else
        {
            experiments.push_back(experiment);
        }

        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // Ends the experiment: everyone gets the base config again. Players' profiles keep the variant
    // they were in, so its report still works.
    server.Delete("/dev/config/experiments/" + ExperimentId, dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto id = request.matches[1].str();
        auto config = app.content.Json();
        auto& experiments = config["experiments"];
        if (!experiments.is_array())
        {
            throw ApiError(404, "not_found", "no experiment " + id);
        }

        const auto removed = std::remove_if(experiments.begin(), experiments.end(),
            [&id](const json& each) { return each.value("id", "") == id; });
        if (removed == experiments.end())
        {
            throw ApiError(404, "not_found", "no experiment " + id);
        }

        experiments.erase(removed, experiments.end());
        app.content.Replace(config, Clock::now());
        SendJson(response, app.content.Json());
    }));

    // Reports for every running experiment.
    server.Get("/dev/experiments", dev([&app](const httplib::Request&, httplib::Response& response)
    {
        const auto players = AllPlayers(app);
        const auto now = Clock::now();
        auto reports = json::array();
        for (const auto& experiment : app.content.Experiments())
        {
            reports.push_back(ExperimentReport(experiment.id, &experiment, players, now));
        }

        SendJson(response, reports);
    }));

    // How each variant is doing; also for an experiment that has ended.
    server.Get("/dev/experiments/" + ExperimentId, dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto id = request.matches[1].str();
        const auto* experiment = FindExperiment(app, id);
        const auto report = ExperimentReport(id, experiment, AllPlayers(app), Clock::now());
        if (experiment == nullptr && report["variants"].empty())
        {
            throw ApiError(404, "not_found", "no experiment " + id);
        }

        SendJson(response, report);
    }));

    // ---------- Players ----------

    server.Get("/dev/players", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        auto list = json::array();
        for (const auto& row : app.storage.ListPlayers(IntParam(request, "limit", 50, 500)))
        {
            list.push_back({
                {"playerId", row.id},
                {"nickname", row.profile.player.nickname},
                {"createdAt", row.createdAt},
                {"updatedAt", row.updatedAt},
                {"runsCompleted", row.profile.player.runsCompleted},
                {"dirtyRubles", row.profile.player.dirtyRubles},
            });
        }

        SendJson(response, list);
    }));

    server.Get(R"(/dev/players/(\d+))", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto profile = app.storage.LoadProfile(PathId(request));
        if (!profile)
        {
            throw ApiError(404, "not_found", "no such player");
        }

        SendJson(response, *profile);
    }));

    // Puts the player in a variant, to try it out. The game shows the variant's config after a restart.
    server.Put(R"(/dev/players/(\d+)/experiments/)" + ExperimentId, dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        const auto experimentId = request.matches[2].str();
        const auto variantId = JsonBody(request).at("variant").get<std::string>();
        const auto* experiment = FindExperiment(app, experimentId);
        if (experiment == nullptr)
        {
            throw ApiError(404, "not_found", "no experiment " + experimentId);
        }
        if (experiment->FindVariant(variantId) == nullptr)
        {
            throw ApiError(404, "not_found", "experiment " + experimentId + " has no variant " + variantId);
        }

        const auto playerId = PathId(request);
        auto profile = app.storage.LoadProfile(playerId);
        if (!profile)
        {
            throw ApiError(404, "not_found", "no such player");
        }

        profile->experiments[experimentId] = variantId;
        profile->savedAt = FormatTime(Clock::now());
        app.storage.SaveProfile(playerId, *profile);
        SendJson(response, *profile);
    }));

    // Replaces the whole profile: GET it, edit it, PUT it back.
    server.Put(R"(/dev/players/(\d+))", dev([&app](const httplib::Request& request, httplib::Response& response)
    {
        auto profile = JsonBody(request).get<GameState>();
        profile.savedAt = FormatTime(Clock::now());
        if (!app.storage.SaveProfile(PathId(request), profile))
        {
            throw ApiError(404, "not_found", "no such player");
        }

        SendJson(response, profile);
    }));
}
