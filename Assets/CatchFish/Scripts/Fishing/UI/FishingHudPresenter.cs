using System;
using UnityEngine;
using VContainer.Unity;

/// <summary>Keeps the run HUD in sync with the minigame every frame.</summary>
public class FishingHudPresenter : IStartable, ITickable, IDisposable
{
    private readonly FishingHudView _view;
    private readonly FishingController _controller;

    public FishingHudPresenter(FishingHudView view, FishingController controller)
    {
        _view = view;
        _controller = controller;
    }

    public void Start()
    {
        _controller.FishShot += OnFishShot;
        _controller.BombExploded += OnBombExploded;
    }

    public void Dispose()
    {
        _controller.FishShot -= OnFishShot;
        _controller.BombExploded -= OnBombExploded;
    }

    public void Tick()
    {
        var session = _controller.Session;
        if (session == null)
        {
            return;
        }

        var running = !_controller.IntroPlaying && session.Phase != FishingPhase.Results;
        _view.SetVisible(running);
        if (!running)
        {
            return;
        }

        var hook = _controller.Hook;
        var hint = _controller.DronePullingFish ? "Shoot the fish in the beam!" : PhaseHint(session.Phase);
        var depth = Mathf.Max(0f, hook.Depth);
        _view.Show(hint, depth, session.MaxDepth, session.Gun.Title, hook.Caught.Count,
            session.Earnings, session.Phase == FishingPhase.Shooting, session.Gun.Automatic,
            session.Phase == FishingPhase.Descent && session.Tools.Fuel > 0f);

        // Out of the water the depth says nothing, and the gauge would cover the fish to shoot.
        if (session.Phase == FishingPhase.Descent || session.Phase == FishingPhase.Ascent)
        {
            _view.ShowDepthGauge(depth, session.MaxDepth);
        }
        else
        {
            _view.HideDepthGauge();
        }
    }

    private void OnFishShot(Vector2 worldPosition, int value) =>
        _view.ShowPopup(worldPosition, value >= 0 ? $"+{value}" : $"-{-value}");

    private void OnBombExploded(Vector2 worldPosition, float radius) => _view.ShowPopup(worldPosition, "BOOM!");

    private static string PhaseHint(FishingPhase phase)
    {
        switch (phase)
        {
            case FishingPhase.Descent: return "Dodge the fish!";
            case FishingPhase.Ascent: return "Catch the fish!";
            case FishingPhase.Lifting: return "Lifting the catch...";
            default: return "Shoot them!";
        }
    }
}
