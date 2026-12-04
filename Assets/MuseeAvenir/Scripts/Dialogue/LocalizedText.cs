using System;
using UnityEngine;

public enum DialogueLanguage
{
    French,
    English
}

// Global language switch. French is the default; set this from a menu later if you want.
public static class DialogueLocalization
{
    public static DialogueLanguage Language { get; set; } = DialogueLanguage.French;
}

// A string with one entry per language. Leave english empty and it falls back to
// french, so you can write the whole game in French and translate later.
[Serializable]
public struct LocalizedText
{
    [TextArea(2, 6)] public string french;
    [TextArea(2, 6)] public string english;

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(french) && string.IsNullOrWhiteSpace(english);

    public string Resolve()
    {
        var wanted = DialogueLocalization.Language == DialogueLanguage.English ? english : french;
        if (!string.IsNullOrWhiteSpace(wanted))
        {
            return wanted;
        }

        // fall back to whichever language was actually written
        if (!string.IsNullOrWhiteSpace(french))
        {
            return french;
        }

        return string.IsNullOrWhiteSpace(english) ? string.Empty : english;
    }
}
