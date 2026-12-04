using UnityEngine;
using UnityEngine.UIElements;

// The HUD shown while a clone take is being recorded:
// - at the top, a red dot and the time left before the take stops on its own (the
//   puzzle's Max Take Seconds), turning red for the last few seconds. A puzzle with no
//   time limit shows the time recorded so far instead;
// - at the bottom, "Press [key] to stop recording", with the CloneEndRecord button of
//   the device last used (sprites below, or the key name as text when none is set).
//
// Put this next to the PanelRenderer that uses DialogueBox.uxml (the DialogueUI object).
public class RecordingHudView : PanelView
{
    const string TimerName = "rec-timer";
    const string TimerTextName = "rec-timer-text";
    const string HintName = "rec-hint";
    const string HintBeforeName = "rec-hint-before";
    const string HintAfterName = "rec-hint-after";
    const string KeyName = "rec-key";
    const string KeyLabelName = "rec-key-label";
    const string KeyIconName = "rec-key-icon";
    const string HiddenClass = "rec--hidden";
    const string UrgentClass = "rec-timer--urgent";
    const string IconModeClass = "rec-key--icon";

    [Tooltip("Text before and after the button.")]
    [SerializeField] private string hintBefore = "Press";
    [SerializeField] private string hintAfter = "to stop recording";
    [Tooltip("The timer turns red when this many seconds are left.")]
    [SerializeField, Min(0f)] private float urgentSeconds = 5f;

    [Header("End-record button sprites")]
    [SerializeField] private ButtonIconSet endRecordIcon;
    [Tooltip("Size of one sheet cell in pixels.")]
    [SerializeField, Min(1)] private int cellSize = 16;
    [Tooltip("Whole numbers keep the pixel art crisp.")]
    [SerializeField, Min(1)] private int iconScale = 2;

    private VisualElement timer;
    private Label timerText;
    private VisualElement hint;
    private Label hintBeforeLabel;
    private Label hintAfterLabel;
    private VisualElement key;
    private Label keyLabel;
    private VisualElement keyIcon;
    private Sprite[] shownLayers;
    private int shownTenths = -1;
    private PlayerBehaviour player;

    protected override void OnDisable()
    {
        base.OnDisable();
        timer = null;
        hint = null;
    }

    protected override void OnUIReloaded(VisualElement root)
    {
        timer = root.Q<VisualElement>(TimerName);
        timerText = timer?.Q<Label>(TimerTextName);
        hint = root.Q<VisualElement>(HintName);
        hintBeforeLabel = hint?.Q<Label>(HintBeforeName);
        hintAfterLabel = hint?.Q<Label>(HintAfterName);
        key = hint?.Q<VisualElement>(KeyName);
        keyLabel = hint?.Q<Label>(KeyLabelName);
        keyIcon = hint?.Q<VisualElement>(KeyIconName);
        shownLayers = null;
        shownTenths = -1;

        if (timerText == null || hint == null || keyLabel == null)
        {
            Debug.LogWarning($"{name}: the UXML needs '{TimerName}' (Label '{TimerTextName}') and '{HintName}' (Label '{KeyLabelName}').", this);
        }
    }

    void Update()
    {
        if (timer == null || hint == null)
        {
            return;
        }

        var puzzle = ClonePuzzle.Active;
        var show = puzzle != null && puzzle.IsRecording;
        timer.EnableInClassList(HiddenClass, !show);
        hint.EnableInClassList(HiddenClass, !show || DialogueRunner.IsBusy);
        if (!show)
        {
            return;
        }

        UpdateTimer(puzzle);
        UpdateHint();
    }

    void UpdateTimer(ClonePuzzle puzzle)
    {
        var limited = puzzle.MaxTakeSeconds > 0f;
        var seconds = limited ? Mathf.Max(0f, puzzle.MaxTakeSeconds - puzzle.TakeSeconds) : puzzle.TakeSeconds;

        // round up while counting down, so "0.0" only shows as the take ends
        var tenths = limited ? Mathf.CeilToInt(seconds * 10f - 0.001f) : Mathf.FloorToInt(seconds * 10f);
        if (tenths != shownTenths && timerText != null)
        {
            shownTenths = tenths;
            timerText.text = $"{tenths / 10}.{tenths % 10}";
        }

        timer.EnableInClassList(UrgentClass, limited && seconds <= urgentSeconds);
    }

    void UpdateHint()
    {
        if (hintBeforeLabel != null)
        {
            hintBeforeLabel.text = hintBefore;
        }

        if (hintAfterLabel != null)
        {
            hintAfterLabel.text = hintAfter;
        }

        var device = InputDeviceTracker.Last;
        var picture = endRecordIcon.For(device);
        var useIcon = keyIcon != null && picture.IsSet;
        key?.EnableInClassList(IconModeClass, useIcon);
        if (useIcon)
        {
            if (picture.layers != shownLayers)
            {
                shownLayers = picture.layers;
                InputIconDrawer.Draw(keyIcon, picture, cellSize, iconScale);
            }

            return;
        }

        if (player == null)
        {
            var controller = PlayerLocator.FindInScene();
            player = controller != null ? controller.GetComponent<PlayerBehaviour>() : null;
        }

        keyLabel.text = InputIconDrawer.KeyName(player != null ? player.EndRecordAction : null, device);
    }
}
