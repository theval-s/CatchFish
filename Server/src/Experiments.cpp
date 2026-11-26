#include "Experiments.h"

#include <cctype>
#include <cmath>
#include <map>
#include <set>

#include "ApiError.h"

using nlohmann::json;

namespace
{
    constexpr int MaxWeight = 1000000;

    // Experiment ids go in URLs (/dev/experiments/{id}).
    bool IsSafeId(const std::string& id)
    {
        if (id.empty() || id.size() > 64)
        {
            return false;
        }

        for (const auto c : id)
        {
            if (!std::isalnum(static_cast<unsigned char>(c)) && c != '-' && c != '_')
            {
                return false;
            }
        }

        return true;
    }

    [[noreturn]] void InvalidConfig(const std::string& message)
    {
        throw ApiError(400, "invalid_config", message);
    }

    double Round2(double value)
    {
        return std::round(value * 100) / 100;
    }
}

const ExperimentVariant* Experiment::FindVariant(const std::string& variantId) const
{
    for (const auto& variant : variants)
    {
        if (variant.id == variantId)
        {
            return &variant;
        }
    }

    return nullptr;
}

std::vector<Experiment> ReadExperiments(const json& config)
{
    std::vector<Experiment> experiments;
    const auto list = config.find("experiments");
    if (list == config.end() || list->is_null())
    {
        return experiments;
    }
    if (!list->is_array())
    {
        InvalidConfig("experiments must be a list");
    }

    std::set<std::string> ids;
    for (const auto& item : *list)
    {
        Experiment experiment;
        experiment.id = item.value("id", "");
        const auto name = "experiment '" + experiment.id + "'";
        if (!IsSafeId(experiment.id) || !ids.insert(experiment.id).second)
        {
            InvalidConfig(name + " needs a unique id of up to 64 letters, digits, - and _");
        }

        std::set<std::string> variantIds;
        auto totalWeight = 0;
        for (const auto& variantItem : item.value("variants", json::array()))
        {
            ExperimentVariant variant;
            variant.id = variantItem.value("id", "");
            variant.weight = variantItem.value("weight", 0);
            variant.config = variantItem.value("config", json::object());

            const auto variantName = name + " variant '" + variant.id + "'";
            if (!IsSafeId(variant.id) || !variantIds.insert(variant.id).second)
            {
                InvalidConfig(variantName + " needs a unique id of up to 64 letters, digits, - and _");
            }
            if (variant.weight < 0 || variant.weight > MaxWeight)
            {
                InvalidConfig(variantName + " needs a weight from 0 to " + std::to_string(MaxWeight));
            }
            if (!variant.config.is_object() || variant.config.contains("experiments") || variant.config.contains("version"))
            {
                InvalidConfig(variantName + ": config must be an object, without experiments or version");
            }

            totalWeight += variant.weight;
            experiment.variants.push_back(std::move(variant));
        }

        if (experiment.variants.size() < 2)
        {
            InvalidConfig(name + " needs at least two variants");
        }
        if (totalWeight == 0)
        {
            InvalidConfig(name + " needs a variant with a weight above 0");
        }

        experiments.push_back(std::move(experiment));
    }

    return experiments;
}

json ExperimentReport(const std::string& id, const Experiment* experiment, const std::vector<Storage::PlayerRow>& players,
    Clock::time_point now)
{
    struct Totals
    {
        int players = 0;
        double runs = 0;
        double quests = 0;
        double dirtyRubles = 0;
        double launderedRubles = 0;
        // Players who joined over a day ago, and those of them who played again a day or more after joining.
        int oldEnough = 0;
        int returned = 0;
    };

    const auto day = std::chrono::hours(24);
    std::vector<std::string> order;
    std::map<std::string, Totals> totals;
    if (experiment != nullptr)
    {
        for (const auto& variant : experiment->variants)
        {
            order.push_back(variant.id);
            totals[variant.id];
        }
    }

    for (const auto& row : players)
    {
        const auto assigned = row.profile.experiments.find(id);
        if (assigned == row.profile.experiments.end())
        {
            continue;
        }

        if (totals.count(assigned->second) == 0)
        {
            order.push_back(assigned->second);
        }

        auto& each = totals[assigned->second];
        each.players++;
        each.runs += row.profile.player.runsCompleted;
        each.quests += static_cast<double>(row.profile.quests.completed.size());
        each.dirtyRubles += row.profile.player.dirtyRubles;
        each.launderedRubles += row.profile.player.launderedRubles;

        const auto created = ParseTime(row.createdAt);
        if (now - created >= day)
        {
            each.oldEnough++;
            if (ParseTime(row.updatedAt) - created >= day)
            {
                each.returned++;
            }
        }
    }

    auto variants = json::array();
    for (const auto& variantId : order)
    {
        const auto& each = totals[variantId];
        const auto average = [&each](double sum) { return each.players > 0 ? Round2(sum / each.players) : 0.0; };
        const auto* variant = experiment != nullptr ? experiment->FindVariant(variantId) : nullptr;
        variants.push_back({
            {"id", variantId},
            {"weight", variant != nullptr ? json(variant->weight) : json(nullptr)},
            {"players", each.players},
            {"runsCompleted", average(each.runs)},
            {"questsCompleted", average(each.quests)},
            {"dirtyRubles", average(each.dirtyRubles)},
            {"launderedRubles", average(each.launderedRubles)},
            {"returnedAfterDay", each.oldEnough > 0 ? json(Round2(1.0 * each.returned / each.oldEnough)) : json(nullptr)},
        });
    }

    return {{"experiment", id}, {"running", experiment != nullptr}, {"variants", variants}};
}
