#include "Content.h"

#include <fstream>
#include <sstream>
#include <stdexcept>

#include "ApiError.h"

using nlohmann::json;

namespace
{
    // Every combination is built and kept, so a few experiments with a few variants each.
    constexpr std::size_t MaxCombinations = 64;

    json ReadJsonFile(const std::string& path)
    {
        std::ifstream file(path);
        if (!file)
        {
            throw std::runtime_error("Can't read " + path);
        }

        std::stringstream text;
        text << file.rdbuf();
        return json::parse(text.str());
    }

    // Players get their own version of the config, not the other variants.
    json WithoutExperiments(json config)
    {
        config.erase("experiments");
        return config;
    }
}

Content::Content(Storage& storage, const std::string& seedPath, Clock::time_point now)
    : _storage(storage), _random(std::random_device{}())
{
    const auto stored = _storage.LoadContent();
    if (!stored)
    {
        Replace(ReadJsonFile(seedPath), now);
        return;
    }

    _live.emplace(Load(json::parse(stored->config)));
    _version = stored->version;
}

int Content::Version() const
{
    return _version;
}

json Content::Json() const
{
    auto config = _live->config;
    config["version"] = _version;
    return config;
}

json Content::BaseJson() const
{
    auto config = _live->base.config;
    config["version"] = _version;
    return config;
}

json Content::PlayerJson(const GameState& state) const
{
    auto config = BuiltFor(state).config;
    config["version"] = _version;
    return config;
}

const GameRules& Content::RulesFor(const GameState& state) const
{
    return BuiltFor(state).rules;
}

const std::vector<Experiment>& Content::Experiments() const
{
    return _live->experiments;
}

GameState Content::CreateProfile(Clock::time_point now)
{
    GameState enrolled;
    Enroll(enrolled);
    auto profile = RulesFor(enrolled).CreateProfile(now);
    profile.experiments = enrolled.experiments;
    return profile;
}

bool Content::Enroll(GameState& state)
{
    auto changed = false;
    for (const auto& experiment : _live->experiments)
    {
        const auto assigned = state.experiments.find(experiment.id);
        if (assigned == state.experiments.end() || experiment.FindVariant(assigned->second) == nullptr)
        {
            state.experiments[experiment.id] = PickVariant(experiment);
            changed = true;
        }
    }

    return changed;
}

void Content::Replace(json config, Clock::time_point now)
{
    // Built before anything is stored: a config the rules refuse never goes live.
    auto loaded = Load(std::move(config));
    _storage.SaveContent(loaded.config.dump(), _version + 1, FormatTime(now));

    _live.emplace(std::move(loaded));
    _version++;
}

Content::Loaded Content::Load(json config)
{
    // The version is the server's to count, whatever the body says.
    config.erase("version");

    auto experiments = ReadExperiments(config);
    std::size_t combinations = 1;
    for (const auto& experiment : experiments)
    {
        combinations *= experiment.variants.size();
        if (combinations > MaxCombinations)
        {
            throw ApiError(400, "invalid_config", "the experiments make over " + std::to_string(MaxCombinations)
                + " combinations of variants; end some first");
        }
    }

    auto base = WithoutExperiments(config);
    GameRules baseRules(base.get<GameConfig>());
    Loaded loaded{std::move(config), std::move(experiments), Built{std::move(base), std::move(baseRules)}, {}};

    // Every combination, so a variant that only breaks the config next to another one is caught too.
    // When two variants change the same value, the later experiment wins.
    struct Combination
    {
        json config;
        std::string key;
        std::string name;
    };

    std::vector<Combination> combos{{loaded.base.config, "", ""}};
    for (const auto& experiment : loaded.experiments)
    {
        std::vector<Combination> next;
        for (const auto& combo : combos)
        {
            for (const auto& variant : experiment.variants)
            {
                auto patched = combo.config;
                patched.merge_patch(variant.config);
                const auto pair = experiment.id + "=" + variant.id;
                next.push_back({std::move(patched), combo.key + pair + ";", combo.name.empty() ? pair : combo.name + ", " + pair});
            }
        }

        combos = std::move(next);
    }

    for (auto& combo : combos)
    {
        try
        {
            GameRules rules(combo.config.get<GameConfig>());
            loaded.variants.emplace(combo.key, Built{std::move(combo.config), std::move(rules)});
        }
        catch (const std::exception& error)
        {
            throw ApiError(400, "invalid_config", "with " + combo.name + ": " + error.what());
        }
    }

    return loaded;
}

const Content::Built& Content::BuiltFor(const GameState& state) const
{
    std::string key;
    for (const auto& experiment : _live->experiments)
    {
        const auto assigned = state.experiments.find(experiment.id);
        key += experiment.id + "=" + (assigned != state.experiments.end() ? assigned->second : "") + ";";
    }

    const auto built = _live->variants.find(key);
    if (built == _live->variants.end())
    {
        throw std::logic_error("the player isn't in every experiment: Enroll them first");
    }

    return built->second;
}

std::string Content::PickVariant(const Experiment& experiment)
{
    auto total = 0;
    for (const auto& variant : experiment.variants)
    {
        total += variant.weight;
    }

    auto roll = std::uniform_int_distribution<int>(0, total - 1)(_random);
    for (const auto& variant : experiment.variants)
    {
        if (roll < variant.weight)
        {
            return variant.id;
        }

        roll -= variant.weight;
    }

    return experiment.variants.back().id;
}
