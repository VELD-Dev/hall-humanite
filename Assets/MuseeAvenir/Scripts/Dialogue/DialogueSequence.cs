using System;
using System.Collections.Generic;
using UnityEngine;

// One line of a conversation.
[Serializable]
public class DialogueLine
{
    public DialogueLine()
    {
    }

    internal DialogueLine(string content)
    {
        text = new LocalizedText { french = content };
    }

    [SerializeField] private LocalizedText text;
    [Tooltip("Looping blip for this line only. Empty uses the sequence's clip.")]
    [SerializeField] private AudioClip voice;
    [Tooltip("0 uses the sequence's speed.")]
    [SerializeField] private float charactersPerSecond;
    [Tooltip("The speaker's real name replaces its hidden name once this line has typed out. " +
             "Only matters for speakers with Name Starts Hidden ticked.")]
    [SerializeField] private bool revealsSpeakerName;

    public LocalizedText Text => text;
    public AudioClip Voice => voice;
    public float CharactersPerSecond => charactersPerSecond;
    public bool RevealsSpeakerName => revealsSpeakerName;
}

// The text content of a conversation. Create one per exhibit, sign or companion beat:
// Assets > Create > Musee Avenir > Dialogue Sequence.
[CreateAssetMenu(menuName = "Musee Avenir/Dialogue Sequence", fileName = "NewDialogue", order = 0)]
public class DialogueSequence : ScriptableObject
{
    [Tooltip("Name shown above the text. The speaking object can override this.")]
    [SerializeField] private LocalizedText speakerName;
    [Tooltip("Short clip looped while the text types out. Leave empty for a silent speaker.")]
    [SerializeField] private AudioClip voice;
    [Tooltip("Typing speed for the whole sequence.")]
    [SerializeField, Min(1f)] private float charactersPerSecond = 32f;
    [SerializeField] private List<DialogueLine> lines = new();

    public LocalizedText SpeakerName => speakerName;
    public AudioClip Voice => voice;
    public float CharactersPerSecond => charactersPerSecond;
    public IReadOnlyList<DialogueLine> Lines => lines;
    public int LineCount => lines.Count;

    // A throwaway one-line sequence, for lines typed straight into an event (Say(string)).
    internal static DialogueSequence Runtime(string text)
    {
        var sequence = CreateInstance<DialogueSequence>();
        sequence.hideFlags = HideFlags.DontSave;
        sequence.SetLine(text);
        return sequence;
    }

    internal void SetLine(string text)
    {
        lines.Clear();
        lines.Add(new DialogueLine(text));
    }
}
