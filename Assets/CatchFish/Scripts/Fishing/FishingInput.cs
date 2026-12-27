using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Shared fishing actions, plus independent steering and drilling pointers during a dive.</summary>
public class FishingInput
{
    private readonly InputActionMap _map;
    private readonly InputAction _steer;
    private readonly InputAction _aim;
    private readonly InputAction _press;
    private int _steerFinger;
    private int _drillFinger;
    private bool _buttonPress;

    public FishingInput()
    {
        if (InputSystem.actions == null)
        {
            throw new InvalidOperationException("No project-wide Input Actions asset is assigned in Project Settings > Input System Package.");
        }

        _map = InputSystem.actions.FindActionMap("Fishing", throwIfNotFound: true);
        _steer = _map.FindAction("Steer", throwIfNotFound: true);
        _aim = _map.FindAction("Aim", throwIfNotFound: true);
        _press = _map.FindAction("Press", throwIfNotFound: true);
    }

    /// <summary>Keyboard steering in [-1, 1].</summary>
    public float SteerAxis => _steer.ReadValue<float>();

    public bool SteerReleasedThisFrame => _steer.WasReleasedThisFrame();

    /// <summary>Mouse button or finger is held down.</summary>
    public bool IsPressing => _press.IsPressed();

    /// <summary>Mouse click or finger tap started this frame.</summary>
    public bool PressedThisFrame => _press.WasPressedThisFrame();

    public Vector2 PointerScreenPosition => _aim.ReadValue<Vector2>();

    public bool DrillHeld { get; private set; }

    private static bool IsTouching(Touchscreen screen, int id)
    {
        if (id == 0) return false;
        foreach (var touch in screen.touches)
        {
            if (touch.touchId.ReadValue() == id && touch.press.isPressed) return true;
        }
        return false;
    }

    /// <summary>Assign a touch when it starts. Lifting either finger never transfers control to the other.</summary>
    public bool ReadHookInput(DrillButton button, out Vector2 position)
    {
        var mouse = Mouse.current;
        DrillHeld = mouse != null && (mouse.rightButton.isPressed || mouse.rightButton.wasPressedThisFrame);
        position = PointerScreenPosition;
        var screen = Touchscreen.current;
        if (screen != null)
        {
            // A release and a new touch can arrive in the same frame. Free the old
            // role first, or a fresh steering drag can accidentally spend fuel.
            if (!IsTouching(screen, _steerFinger)) _steerFinger = 0;
            if (!IsTouching(screen, _drillFinger)) _drillFinger = 0;
            var steering = false;
            var drilling = false;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed && !touch.press.wasPressedThisFrame) continue;

                var id = touch.touchId.ReadValue();
                if (id == 0) continue;
                var point = touch.position.ReadValue();
                if (id != _drillFinger && id != _steerFinger)
                {
                    if (button.Visible && _drillFinger == 0 &&
                        (_steerFinger != 0 || button.Contains(touch.startPosition.ReadValue())))
                    {
                        _drillFinger = id;
                    }
                    else if (_steerFinger == 0)
                    {
                        _steerFinger = id;
                    }
                }

                if (id == _steerFinger)
                {
                    position = point;
                    steering = true;
                }
                if (id == _drillFinger) drilling = true;
            }

            DrillHeld |= drilling;
            if (steering || drilling) return steering;
        }

        if (PressedThisFrame) _buttonPress = button.Contains(position);
        if (_buttonPress)
        {
            DrillHeld |= IsPressing || PressedThisFrame;
            _buttonPress = IsPressing;
            return false;
        }
        return IsPressing;
    }

    public void Enable() => _map.Enable();

    public void Disable() => _map.Disable();
}
