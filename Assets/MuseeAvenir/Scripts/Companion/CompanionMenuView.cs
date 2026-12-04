using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// The little menu opened with the TalkToCompanion button: ask the companion to be
// quieter, to tell you everything (Clippy mode), to wait here or to follow again.
// Up/down (stick, d-pad, W/S) picks an entry, DialogueNext confirms, TalkToCompanion or
// the end-record button closes it. It cannot open during a dialogue, and closes if one
// starts. The player stands still while it is open.
//
// Each choice can have the companion answer with a speech bubble (Replies below).
//
// Put this next to the PanelRenderer that uses DialogueBox.uxml (the DialogueUI object).
public class CompanionMenuView : PanelView
{
    const string RootName = "companion-menu";
    const string TitleName = "companion-menu-title";
    const string ItemsName = "companion-menu-items";
    const string HintName = "companion-menu-hint";
    const string HiddenClass = "companion-menu--hidden";
    const string ItemClass = "companion-menu-item";
    const string SelectedClass = "companion-menu-item--selected";

    public static CompanionMenuView Active { get; private set; }
    public static bool IsOpen => Active != null && Active.open;

    [System.Serializable]
    public struct Texts
    {
        public LocalizedText beQuiet;
        public LocalizedText talkAgain;
        public LocalizedText clippyMode;
        public LocalizedText normalChatter;
        public LocalizedText waitHere;
        public LocalizedText followMe;
        public LocalizedText close;
        [Tooltip("{0} = confirm button, {1} = close button.")]
        public LocalizedText hint;
    }

    [System.Serializable]
    public struct Replies
    {
        public DialogueSequence beQuiet;
        public DialogueSequence talkAgain;
        public DialogueSequence clippyMode;
        public DialogueSequence normalChatter;
        public DialogueSequence waitHere;
        public DialogueSequence followMe;
    }

    [SerializeField] private Texts texts = new()
    {
        beQuiet = new LocalizedText { english = "Could you be a bit quieter?" },
        talkAgain = new LocalizedText { english = "You can talk again." },
        clippyMode = new LocalizedText { english = "Tell me everything! (Clippy mode)" },
        normalChatter = new LocalizedText { english = "Back to normal chatter." },
        waitHere = new LocalizedText { english = "Wait here." },
        followMe = new LocalizedText { english = "Follow me." },
        close = new LocalizedText { english = "Never mind." },
        hint = new LocalizedText { english = "[{0}] Choose   [{1}] Close" },
    };

    [Tooltip("Optional bubbles the companion answers each choice with.")]
    [SerializeField] private Replies replies;

    [Tooltip("Seconds before a held direction scrolls to the next entry.")]
    [SerializeField, Min(0.05f)] private float repeatDelay = 0.35f;

    private struct Entry
    {
        public string label;
        public System.Action action;
    }

    private readonly List<Entry> entries = new();
    private VisualElement root;
    private Label title;
    private VisualElement items;
    private Label hint;
    private bool open;
    private int selected;
    private int heldDirection;
    private float repeatAt;
    private PlayerBehaviour player;

    protected override void OnEnable()
    {
        base.OnEnable();
        Active = this;
    }

    protected override void OnDisable()
    {
        open = false;
        base.OnDisable();
        root = null;

        if (Active == this)
        {
            Active = null;
        }
    }

    protected override void OnUIReloaded(VisualElement panelRoot)
    {
        root = panelRoot.Q<VisualElement>(RootName);
        title = root?.Q<Label>(TitleName);
        items = root?.Q<VisualElement>(ItemsName);
        hint = root?.Q<Label>(HintName);

        if (root == null || items == null)
        {
            Debug.LogWarning($"{name}: the UXML needs '{RootName}' with '{ItemsName}' inside.", this);
            return;
        }

        Refresh();
    }

    public void Toggle()
    {
        if (open)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Open()
    {
        if (open || root == null || DialogueRunner.IsBusy || CompanionFollower.Active == null)
        {
            return;
        }

        open = true;
        selected = 0;
        heldDirection = 0;
        Refresh();
    }

    public void Close()
    {
        if (!open)
        {
            return;
        }

        open = false;
        Refresh();
    }

    public void Confirm()
    {
        if (!open || selected < 0 || selected >= entries.Count)
        {
            return;
        }

        var action = entries[selected].action;
        Close();
        action?.Invoke();
    }

    void Update()
    {
        if (!open)
        {
            return;
        }

        // a dialogue starting (a trigger, a zone) takes over
        if (DialogueRunner.IsBusy || CompanionFollower.Active == null)
        {
            Close();
            return;
        }

        Navigate();
    }

    // Up/down with a repeat while held, from the same Move action the player walks with.
    void Navigate()
    {
        ResolvePlayer();
        var move = player != null && player.MoveAction != null ? player.MoveAction.ReadValue<Vector2>() : Vector2.zero;
        var direction = move.y > 0.5f ? -1 : move.y < -0.5f ? 1 : 0;

        if (direction == 0)
        {
            heldDirection = 0;
            return;
        }

        if (direction == heldDirection && Time.unscaledTime < repeatAt)
        {
            return;
        }

        repeatAt = Time.unscaledTime + (direction == heldDirection ? repeatDelay * 0.5f : repeatDelay);
        heldDirection = direction;
        selected = (selected + direction + entries.Count) % entries.Count;
        ShowSelection();
    }

    void ResolvePlayer()
    {
        if (player == null)
        {
            var controller = PlayerLocator.FindInScene();
            player = controller != null ? controller.GetComponent<PlayerBehaviour>() : null;
        }
    }

    // Rebuilds the entries from the companion's current state.
    void Refresh()
    {
        if (root == null)
        {
            return;
        }

        ResolvePlayer();

        root.EnableInClassList(HiddenClass, !open);
        if (!open)
        {
            return;
        }

        var companion = CompanionFollower.Active;
        var speaker = companion != null ? companion.GetComponent<DialogueSpeaker>() : null;
        var chatter = CompanionChatter.Active;

        if (title != null)
        {
            title.text = speaker != null ? speaker.ResolveName(null) : companion != null ? companion.name : string.Empty;
        }

        entries.Clear();
        if (chatter != null)
        {
            var mode = chatter.TalkMode;
            entries.Add(mode == CompanionTalkMode.Quiet
                ? Item(texts.talkAgain, () => SetMode(CompanionTalkMode.Normal, replies.talkAgain))
                : Item(texts.beQuiet, () => SetMode(CompanionTalkMode.Quiet, replies.beQuiet)));
            entries.Add(mode == CompanionTalkMode.Chatty
                ? Item(texts.normalChatter, () => SetMode(CompanionTalkMode.Normal, replies.normalChatter))
                : Item(texts.clippyMode, () => SetMode(CompanionTalkMode.Chatty, replies.clippyMode)));
        }

        if (companion != null)
        {
            entries.Add(companion.IsWaiting
                ? Item(texts.followMe, () => { companion.Follow(); Reply(replies.followMe); })
                : Item(texts.waitHere, () => { companion.Wait(); Reply(replies.waitHere); }));
        }

        entries.Add(Item(texts.close, null));

        items.Clear();
        foreach (var entry in entries)
        {
            var label = new Label(entry.label) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(ItemClass);
            items.Add(label);
        }

        selected = Mathf.Clamp(selected, 0, entries.Count - 1);
        ShowSelection();

        if (hint != null)
        {
            var device = InputDeviceTracker.Last;
            hint.text = string.Format(texts.hint.Resolve(),
                InputIconDrawer.KeyName(player != null ? player.DialogueNextAction : null, device),
                InputIconDrawer.KeyName(player != null ? player.CompanionAction : null, device));
        }
    }

    void ShowSelection()
    {
        for (var i = 0; i < items.childCount; i++)
        {
            items[i].EnableInClassList(SelectedClass, i == selected);
        }
    }

    static Entry Item(LocalizedText text, System.Action action)
    {
        return new Entry { label = text.Resolve(), action = action };
    }

    static void SetMode(CompanionTalkMode mode, DialogueSequence reply)
    {
        if (CompanionChatter.Active != null)
        {
            CompanionChatter.Active.TalkMode = mode;
        }

        Reply(reply);
    }

    // A direct answer, so it plays whatever the talk mode.
    static void Reply(DialogueSequence reply)
    {
        var companion = CompanionFollower.Active;
        var speaker = companion != null ? companion.GetComponent<DialogueSpeaker>() : null;
        if (reply != null && speaker != null)
        {
            speaker.ShowBubble(reply);
        }
    }
}
