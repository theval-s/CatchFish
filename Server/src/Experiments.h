#pragma once

#include <string>
#include <vector>

#include <nlohmann/json.hpp>

#include "Storage.h"
#include "TimeFormat.h"

/// One group of an experiment.
struct ExperimentVariant
{
    std::string id;
    // Share of the players who join from now on; 0 = nobody new, the players already in it stay.
    int weight = 0;
    // A JSON merge patch (RFC 7386) on the config, for this variant's players: objects merge, anything
    // else (arrays too) is replaced whole. {} = the config as it is.
    nlohmann::json config = nlohmann::json::object();
};

/// An A/B test: every player gets one of the variants, picked by weight, and keeps it.
struct Experiment
{
    std::string id;
    std::vector<ExperimentVariant> variants;

    const ExperimentVariant* FindVariant(const std::string& variantId) const;
};

/// Reads config["experiments"] (none if it's missing) and checks it: ids unique and URL-safe, at least two
/// variants, weights not negative and not all 0, patches that are objects and leave "experiments" alone.
/// Throws ApiError 400 invalid_config otherwise.
std::vector<Experiment> ReadExperiments(const nlohmann::json& config);

/// How each variant is doing, from the players' profiles (GET /dev/experiments/{id}). `experiment` is null
/// when it has ended: its variants then come from the profiles alone.
nlohmann::json ExperimentReport(const std::string& id, const Experiment* experiment,
    const std::vector<Storage::PlayerRow>& players, Clock::time_point now);
