#pragma once

#include <map>
#include <optional>
#include <random>
#include <string>
#include <vector>

#include <nlohmann/json.hpp>

#include "Experiments.h"
#include "GameRules.h"
#include "Storage.h"

/// The live game config: the JSON clients get from /config and the rules built from it. It lives in
/// the database so the dev API can change it without a restart; each change bumps the version.
/// Its experiments give players different versions of it: every combination of variants is built and
/// checked when the config changes, and each player gets the one their variants make.
class Content
{
public:
    /// Loads the config from the database. An empty database is seeded from seedPath.
    Content(Storage& storage, const std::string& seedPath, Clock::time_point now);

    int Version() const;

    /// The config as stored, experiments included, with "version" added: what the dev API edits.
    nlohmann::json Json() const;

    /// What /config sends without a player: the config without its experiments.
    nlohmann::json BaseJson() const;

    /// What /config sends a player: the config with their variants applied, without the experiments.
    /// The player must be enrolled first (Enroll).
    nlohmann::json PlayerJson(const GameState& state) const;

    /// The rules with the player's variants applied. The player must be enrolled first (Enroll).
    const GameRules& RulesFor(const GameState& state) const;

    const std::vector<Experiment>& Experiments() const;

    /// A new player's profile, already in every experiment.
    GameState CreateProfile(Clock::time_point now);

    /// Puts the player in every running experiment they aren't in yet (or whose variant is gone),
    /// picking a variant at random by weight. True if anything changed.
    bool Enroll(GameState& state);

    /// Checks the whole config (GameRules, the experiments, every combination of variants) and saves it
    /// as the next version. Throws ApiError invalid_config and keeps the current one if it isn't valid.
    void Replace(nlohmann::json config, Clock::time_point now);

private:
    /// The config for one combination of variants, as /config sends it, and its rules.
    struct Built
    {
        nlohmann::json config;
        GameRules rules;
    };

    struct Loaded
    {
        nlohmann::json config;
        std::vector<Experiment> experiments;
        Built base;
        // "experiment=variant;…" for each experiment in order → that combination.
        std::map<std::string, Built> variants;
    };

    /// Builds and checks everything before anything changes.
    static Loaded Load(nlohmann::json config);
    const Built& BuiltFor(const GameState& state) const;
    std::string PickVariant(const Experiment& experiment);

    Storage& _storage;
    std::optional<Loaded> _live;
    int _version = 0;
    std::mt19937 _random;
};
