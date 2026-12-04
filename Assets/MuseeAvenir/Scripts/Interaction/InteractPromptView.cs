using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UIElements;

// The "[E] Look at the exhibit" popup. Shows while the player has an interactable in
// focus, with the interactable's Prompt text and the interact button for the device last
// used: the keyboard key, Triangle on a PlayStation controller, Y on any other gamepad.
// Each button is drawn with the sprites set below (from the UI_InputPrompts sheet); a
// device with no sprite set falls back to a text badge. A bar under the button fills
// while it is held, since Interact is a Hold action.
//
// Put this next to the PanelRenderer that uses DialogueBox.uxml (the DialogueUI object).
public class InteractPromptView : PanelView
{
    const string RootName = "interact-prompt";
    const string KeyName = "interact-key";
    const string FillName = "interact-key-fill";
    const string KeyLabelName = "interact-key-label";
    const string IconName = "interact-key-icon";
    const string IconModeClass = "interact-key--icon";
    const string TextName = "interact-text";
    const string HiddenClass = "interact-prompt--hidden";
    const string WideKeyClass = "interact-key--wide";

    [Tooltip("Left empty, the InteractionController in the scene.")]
    [SerializeField] private InteractionController controller;

    [Header("Button sprites")]
    [SerializeField] private ButtonIcon keyboardIcon;
    [SerializeField] private ButtonIcon playStationIcon;
    [SerializeField] private ButtonIcon xboxIcon;
    [Tooltip("Size of one sheet cell in pixels.")]
    [SerializeField, Min(1)] private int cellSize = 16;
    [Tooltip("Whole numbers keep the pixel art crisp.")]
    [SerializeField, Min(1)] private int iconScale = 2;

    private VisualElement prompt;
    private VisualElement fill;
    private Label keyLabel;
    private VisualElement icon;
    private Sprite[] shownLayers;
    private Label text;
    private PlayerBehaviour player;

    protected override void OnDisable()
    {
        base.OnDisable();
        prompt = null;
        fill = null;
        icon = null;
        shownLayers = null;
        keyLabel = null;
        text = null;
    }

    protected override void OnUIReloaded(VisualElement root)
    {
        prompt = root.Q<VisualElement>(RootName);
        fill = prompt?.Q<VisualElement>(FillName);
        keyLabel = prompt?.Q<Label>(KeyLabelName);
        icon = prompt?.Q<VisualElement>(IconName);
        shownLayers = null;
        text = prompt?.Q<Label>(TextName);

        if (prompt == null || keyLabel == null || text == null)
        {
            Debug.LogWarning($"{name}: the UXML needs '{RootName}' with Labels '{KeyLabelName}' and '{TextName}'.", this);
        }
    }

    void Update()
    {
        if (prompt == null)
        {
            return;
        }

        if (controller == null)
        {
            controller = PlayerLocator.FindInScene();
        }

        var focused = controller != null ? controller.Focused : null;
        var show = focused != null && !DialogueRunner.IsBusy && !CompanionMenuView.IsOpen;
        prompt.EnableInClassList(HiddenClass, !show);
        if (!show)
        {
            return;
        }

        if (player == null)
        {
            player = controller.GetComponent<PlayerBehaviour>();
        }

        var action = player != null ? player.InteractAction : null;
        var device = InputDeviceTracker.Last;
        var picture = IconFor(device);
        var useIcon = icon != null && picture.IsSet;
        keyLabel.parent.EnableInClassList(IconModeClass, useIcon);
        if (useIcon)
        {
            ShowIcon(picture.layers);
        }
        else
        {
            var key = InputIconDrawer.KeyName(action, device);
            keyLabel.text = key;
            keyLabel.parent.EnableInClassList(WideKeyClass, key.Length > 2);
        }

        text.text = focused.Prompt;

        if (fill != null)
        {
            // 0 when idle, rising to 1 while the hold is in progress
            var progress = action != null && action.IsInProgress() ? action.GetTimeoutCompletionPercentage() : 0f;
            fill.style.width = Length.Percent(Mathf.Clamp01(progress) * 100f);
        }
    }

    ButtonIcon IconFor(InputDevice device)
    {
        if (device is DualShockGamepad)
        {
            return playStationIcon;
        }

        return device is Gamepad ? xboxIcon : keyboardIcon;
    }

    // Rebuilds the stacked sprites only when the device (and so the picture) changes.
    void ShowIcon(Sprite[] layers)
    {
        if (layers == shownLayers)
        {
            return;
        }

        shownLayers = layers;
        InputIconDrawer.Draw(icon, new ButtonIcon { layers = layers }, cellSize, iconScale);
    }
}
