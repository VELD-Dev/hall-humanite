using UnityEngine;
using UnityEngine.UIElements;

// The dialogue box. Put this next to a PanelRenderer whose Visual Tree Asset is
// DialogueBox.uxml (or your own UXML using the same element names).
public class DialogueView : PanelView
{
    const string RootName = "dialogue-root";
    const string SpeakerName = "speaker";
    const string BodyName = "body";
    const string ContinueName = "continue";
    const string RootHiddenClass = "dialogue-root--hidden";
    const string ContinueHiddenClass = "dialogue-continue--hidden";

    private VisualElement box;
    private Label speakerLabel;
    private Label bodyLabel;
    private VisualElement continueHint;
    private RichTextTyper bodyTyper;

    // Kept so the state survives a rebuild of the tree.
    private bool visible;
    private string speaker = string.Empty;
    private string body = string.Empty;
    private int bodyRevealed = int.MaxValue;
    private bool continueVisible;

    // Characters in the current body once its tags are removed: how far a reveal counts.
    public int BodyLength => bodyTyper != null ? bodyTyper.Length : RichTextTyper.VisibleLength(RichTextTyper.Prepare(body));

    public void SetVisible(bool show)
    {
        visible = show;
        box?.EnableInClassList(RootHiddenClass, !visible);
    }

    public void SetSpeaker(string name)
    {
        speaker = name ?? string.Empty;
        ApplySpeaker();
    }

    // Rich text and the <wave>/<shake>/<rainbow> effects are allowed: see RichTextTyper.
    // visibleCharacters starts a typewriter reveal; leave it out to show the whole text.
    public void SetBody(string text, int visibleCharacters = int.MaxValue)
    {
        body = text ?? string.Empty;
        bodyRevealed = visibleCharacters;
        bodyTyper?.SetText(body, bodyRevealed);
    }

    public void SetBodyRevealed(int visibleCharacters)
    {
        bodyRevealed = visibleCharacters;
        bodyTyper?.SetRevealed(bodyRevealed);
    }

    void Update()
    {
        if (visible)
        {
            bodyTyper?.Tick();
        }
    }

    public void SetContinueHint(bool show)
    {
        continueVisible = show;
        continueHint?.EnableInClassList(ContinueHiddenClass, !continueVisible);
    }

    protected override void OnUIReloaded(VisualElement root)
    {
        box = root.Q<VisualElement>(RootName);
        speakerLabel = box?.Q<Label>(SpeakerName);
        bodyLabel = box?.Q<Label>(BodyName);
        continueHint = box?.Q<VisualElement>(ContinueName);

        if (box == null || bodyLabel == null)
        {
            Debug.LogWarning($"{name}: the UXML needs '{RootName}' with a Label named '{BodyName}' inside.", this);
            return;
        }

        bodyTyper?.Detach();
        bodyTyper = new RichTextTyper(bodyLabel);
        if (speakerLabel != null)
        {
            speakerLabel.enableRichText = true;
        }

        // a fresh tree starts at its UXML defaults
        SetVisible(visible);
        ApplySpeaker();
        SetBody(body, bodyRevealed);
        SetContinueHint(continueVisible);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        bodyTyper?.Detach();
        bodyTyper = null;
        box = null;
        speakerLabel = null;
        bodyLabel = null;
        continueHint = null;
    }

    void ApplySpeaker()
    {
        if (speakerLabel == null)
        {
            return;
        }

        speakerLabel.text = speaker;
        speakerLabel.style.display = string.IsNullOrEmpty(speaker) ? DisplayStyle.None : DisplayStyle.Flex;
    }
}
