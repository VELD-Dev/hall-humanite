using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UIElements;

// One button picture. Several sprites are stacked when the sheet splits a symbol over
// two tiles (the PlayStation shapes), each placed where it sits in its 16 px cell.
[System.Serializable]
public struct ButtonIcon
{
    public Sprite[] layers;
    public bool IsSet => layers != null && layers.Length > 0 && layers[0] != null;
}

// The same action drawn for each kind of device.
[System.Serializable]
public struct ButtonIconSet
{
    public ButtonIcon keyboard;
    public ButtonIcon playStation;
    public ButtonIcon xbox;

    public ButtonIcon For(InputDevice device)
    {
        if (device is DualShockGamepad)
        {
            return playStation;
        }

        return device is Gamepad ? xbox : keyboard;
    }
}

// Remembers which device the player used last, so prompts show the right buttons.
// Only real use counts: an idle controller keeps reporting zeroes (the UI's Navigate
// action fires constantly with a centred stick) and would otherwise steal the prompts.
public static class InputDeviceTracker
{
    public static InputDevice Last { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        Last = null;
        InputSystem.onActionChange -= OnActionChange;
        InputSystem.onActionChange += OnActionChange;
    }

    static void OnActionChange(object obj, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed && change != InputActionChange.ActionStarted)
        {
            return;
        }

        if (obj is InputAction action && action.activeControl != null && action.activeControl.IsActuated(0.5f))
        {
            Last = action.activeControl.device;
        }
    }
}

public static class InputIconDrawer
{
    // Fills `container` with the icon's sprites, sized cellSize * scale. Returns false
    // (and leaves the container empty) when the icon has no sprites.
    public static bool Draw(VisualElement container, ButtonIcon icon, int cellSize, int scale)
    {
        container.Clear();
        if (!icon.IsSet)
        {
            return false;
        }

        var size = cellSize * scale;
        container.style.width = size;
        container.style.height = size;

        foreach (var sprite in icon.layers)
        {
            if (sprite == null)
            {
                continue;
            }

            // the sheet is sliced tight around each picture: put it back where it sits
            // inside its cell, so layers from neighbouring cells line up
            var rect = sprite.rect;
            var cellLeft = Mathf.Floor(rect.x / cellSize) * cellSize;
            var cellTop = (Mathf.Floor(rect.y / cellSize) + 1) * cellSize;

            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = (rect.x - cellLeft) * scale;
            layer.style.top = (cellTop - rect.yMax) * scale;
            layer.style.width = rect.width * scale;
            layer.style.height = rect.height * scale;
            layer.style.backgroundImage = new StyleBackground(sprite);
            container.Add(layer);
        }

        return true;
    }

    // Text for the button, for when no sprite is set: the keyboard key the action is
    // bound to, Triangle/Circle... on PlayStation, the Xbox letter on other gamepads.
    public static string KeyName(InputAction action, InputDevice device)
    {
        if (device is Gamepad pad)
        {
            var control = BoundControl(action, pad);
            if (pad is DualShockGamepad)
            {
                return NameOf(control);
            }

            return XboxName(control) ?? "?";
        }

        return NameOf(BoundControl(action, Keyboard.current));
    }

    // Some keys have a blank display name (Space): use the control's own name then.
    static string NameOf(InputControl control)
    {
        if (control == null)
        {
            return "?";
        }

        if (!string.IsNullOrWhiteSpace(control.displayName))
        {
            return control.displayName;
        }

        var raw = control.name;
        return string.IsNullOrEmpty(raw) ? "?" : char.ToUpperInvariant(raw[0]) + raw.Substring(1);
    }

    static InputControl BoundControl(InputAction action, InputDevice device)
    {
        if (action == null || device == null)
        {
            return null;
        }

        foreach (var control in action.controls)
        {
            if (control.device == device)
            {
                return control;
            }
        }

        return null;
    }

    // Generic gamepads name their face buttons by position; show the Xbox letters.
    static string XboxName(InputControl control)
    {
        if (control == null)
        {
            return null;
        }

        switch (control.name)
        {
            case "buttonNorth": return "Y";
            case "buttonSouth": return "A";
            case "buttonEast": return "B";
            case "buttonWest": return "X";
            default: return control.displayName;
        }
    }
}
