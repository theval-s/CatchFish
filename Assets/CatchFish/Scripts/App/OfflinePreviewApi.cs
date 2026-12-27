#if UNITY_EDITOR
using System.Linq;
using UnityEngine;

/// <summary>Seeds an editor-only profile that never opens the device save.</summary>
internal static class OfflinePreviewApi
{
    public static IApiClient Create(PreviewMode mode) => LocalApiClient.CreatePreview((config, state) =>
    {
        state.Player.RunsCompleted = 1;
        state.Player.Nickname = "Preview";
        if (mode == PreviewMode.Hub)
        {
            state.Player.DirtyRubles = 1_000_000;
            state.Player.LaunderedRubles = 1_000_000;
            state.Player.Reputation = 10_000;
            var apartment = config.Home.Find(o => o.Id == "apartment");
            if (apartment != null)
            {
                state.Home[apartment.Id] = new HomeObjectState
                {
                    Level = Mathf.Clamp(OfflinePreview.ApartmentLevel, 0, apartment.MaxLevel),
                };
            }

            state.Quests.Active.Clear();
            state.Quests.Completed = config.Quests.Select(q => q.Id).ToList();
        }
    });
}
#endif
