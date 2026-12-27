using System;
using System.Collections.Generic;

/// <summary>Applies offline progression rules to a private working copy of the device profile.</summary>
internal sealed class LocalGameRules
{
    private const float DepthTolerance = 5f;
    private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly GameConfig _config;

    public LocalGameRules(GameConfig config)
    {
        _config = config;
    }

    public GameState CreateProfile(DateTime now)
    {
        var state = new GameState();
        state.Player.Nickname = "Fisher" + new Random().Next(1000, 10000);
        state.Quests.Active.AddRange(_config.StartingQuests);
        state.School.LastTransactionAt = now;
        return state;
    }

    public bool Refresh(GameState state, DateTime now)
    {
        var quests = state.Quests;
        var changed = quests.Active.RemoveAll(id => !_config.Quests.Exists(q => q.Id == id)) > 0;
        foreach (var quest in _config.Quests)
        {
            if (quest.AutoStart && !quests.Active.Contains(quest.Id) && !quests.Completed.Contains(quest.Id))
            {
                quests.Active.Add(quest.Id);
                changed = true;
            }
        }

        var school = state.School;
        var since = school.LastTransactionAt;
        var minutes = (now - since).Ticks / TimeSpan.TicksPerMinute;
        if (minutes <= 0)
        {
            return changed;
        }

        var counted = Math.Min(minutes, _config.School.OfflineCapMinutes);
        school.LastTransactionAt = counted < minutes ? now : since.AddMinutes(minutes);
        if (!_config.Features.School)
        {
            return true;
        }

        var player = state.Player;
        foreach (var data in _config.School.Classes)
        {
            if (school.Classes.TryGetValue(data.Id, out var group) && group.HasTutor)
            {
                var available = Math.Min(player.DirtyRubles, int.MaxValue - player.LaunderedRubles);
                var amount = (int)Math.Min(available, data.LaunderAt(group.Students) * counted);
                player.DirtyRubles -= amount;
                player.LaunderedRubles += amount;
                player.Reputation = (int)Math.Min(int.MaxValue, player.Reputation + data.RepAt(group.Students) * counted);
            }
        }

        return true;
    }

    public void StartRun(GameState state, DateTime now)
    {
        // A new run supersedes an interrupted one. Only the current id can be paid out.
        state.ActiveRun = new ActiveRunState
        {
            Id = Guid.NewGuid().ToString("N"),
            StartedAt = now,
            MaxDepth = state.Equipment.Get(EquipmentSlots.Line).Value,
        };
    }

    public void CompleteRun(GameState state, RunResult result)
    {
        var run = state.ActiveRun;
        Require(run != null && result != null && run.Id == result.RunId, "no_active_run");
        Require(result.ShotFish != null && result.ShockedFish != null, "invalid_run");
        foreach (var pair in result.ShockedFish)
        {
            Require(result.ShotFish.TryGetValue(pair.Key, out var shots) && pair.Value >= 0 && pair.Value <= shots,
                "invalid_run");
        }

        if (!string.IsNullOrEmpty(result.BittenBy))
        {
            var shark = _config.Fish.Find(f => f.Id == result.BittenBy);
            Require(shark != null && shark.IsKind(FishKinds.Shark) && shark.MinDepth <= run.MaxDepth + DepthTolerance
                && result.ShotFish.Count == 0, "invalid_run");
        }

        var player = state.Player;
        long earnings = 0;
        foreach (var pair in result.ShotFish)
        {
            var fish = _config.Fish.Find(f => f.Id == pair.Key);
            Require(fish != null && !fish.IsKind(FishKinds.Shark) && pair.Value >= 0
                && fish.MinDepth <= run.MaxDepth + DepthTolerance, "invalid_run");
            result.ShockedFish.TryGetValue(pair.Key, out var shocked);
            earnings += (long)fish.Value * (pair.Value - shocked) + (long)(fish.Value / 2) * shocked;
            if (fish.IsCollectible)
            {
                Grant(player, fish.Id, pair.Value);
            }
        }

        var balance = Math.Max(0L, player.DirtyRubles + earnings);
        Require(balance <= int.MaxValue, "invalid_run");
        player.DirtyRubles = (int)balance;
        player.RunsCompleted++;
        state.ActiveRun = null;
    }

    public void BuyGear(GameState state, string id)
    {
        Require(_config.Features.Shop, ApiException.FeatureOff);
        Require(!string.IsNullOrEmpty(id) && state.Equipment.TryEquip(id, state.Player), "cannot_equip");
    }

    public void CompleteQuest(GameState state, int id)
    {
        var quest = _config.Quests.Find(q => q.Id == id);
        var progress = state.Quests;
        Require(quest != null && progress.Active.Remove(id), "quest_not_active");
        Spend(state.Player, quest.Requirements);
        progress.Completed.Add(id);
        foreach (var next in quest.UnlocksId)
        {
            if (!progress.Active.Contains(next) && !progress.Completed.Contains(next))
            {
                progress.Active.Add(next);
            }
        }
    }

    public void HireTutor(GameState state, string id)
    {
        var data = GetClass(id);
        var classes = state.School.Classes;
        Require(!classes.TryGetValue(id, out var group) || !group.HasTutor, "tutor_hired");
        Spend(state.Player, data.TutorCost);
        classes[id] = new SchoolClassState { HasTutor = true };
    }

    public void AddStudent(GameState state, string id)
    {
        var data = GetClass(id);
        Require(state.School.Classes.TryGetValue(id, out var group) && group.HasTutor, "no_tutor");
        Require(group.Students < data.MaxStudents, "class_full");
        Spend(state.Player, data.StudentCostAt(group.Students));
        group.Students++;
    }

    public void UpgradeHome(GameState state, string id, bool buyStep)
    {
        Require(_config.Features.Home, ApiException.FeatureOff);
        var data = _config.Home.Find(o => o.Id == id);
        Require(data != null, "unknown_home_object");
        if (!state.Home.TryGetValue(id, out var home))
        {
            home = new HomeObjectState();
            state.Home[id] = home;
        }

        Require(home.Level < data.MaxLevel, "home_maxed");
        var level = data.Levels[home.Level];
        if (buyStep)
        {
            Require(home.Steps < level.RequiredProgressSteps, "steps_full");
            Require(state.Player.LaunderedRubles >= level.ProgressCost, "not_enough_resources");
            state.Player.LaunderedRubles -= level.ProgressCost;
            home.Steps++;
        }

        var ready = home.Steps == level.RequiredProgressSteps
            && level.PrerequisiteQuests.TrueForAll(state.Quests.Completed.Contains);
        Require(buyStep || ready, "home_not_ready");
        if (ready)
        {
            home.Level++;
            home.Steps = 0;
        }
    }

    public static void SetNickname(GameState state, string nickname)
    {
        var error = NicknameService.Validate(nickname);
        if (error != null)
        {
            throw new ApiException("invalid_nickname", error);
        }

        state.Player.Nickname = nickname.Trim(' ');
    }

    public void ClaimDailyReward(GameState state, DateTime now)
    {
        var track = _config.DailyRewards;
        Require(_config.Features.DailyRewards && track.Days.Count > 0, ApiException.FeatureOff);
        var today = (int)Math.Floor((now - Epoch).TotalDays + track.UtcOffsetHours / 24.0);
        var daily = state.Daily;
        Require(today > daily.LastClaimDay, "already_claimed");
        var day = daily.NextDay % track.Days.Count;
        foreach (var pair in track.Days[day])
        {
            Grant(state.Player, pair.Key, pair.Value);
        }

        daily.NextDay = (day + 1) % track.Days.Count;
        daily.LastClaimDay = today;
    }

    private SchoolClassData GetClass(string id)
    {
        Require(_config.Features.School, ApiException.FeatureOff);
        return _config.School.Classes.Find(c => c.Id == id) ?? throw new ApiException("unknown_class", id);
    }

    private static void Grant(PlayerState player, string id, int amount)
    {
        var total = (long)player.GetResource(id) + amount;
        Require(total <= int.MaxValue, "resource_overflow");
        player.SetResource(id, (int)total);
    }

    private static void Spend(PlayerState player, Dictionary<string, int> cost)
    {
        foreach (var pair in cost)
        {
            var balance = player.GetResource(pair.Key);
            Require(balance >= pair.Value, "not_enough_resources");
            player.SetResource(pair.Key, balance - pair.Value);
        }
    }

    private static void Require(bool allowed, string code)
    {
        if (!allowed)
        {
            throw new ApiException(code, "Local action refused.");
        }
    }
}
