using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

// Drives a UI Toolkit Label for typed-out dialogue: rich text, a typewriter reveal and
// animated text effects.
//
// Rich text: Labels parse TextMeshPro-style tags themselves - <color=#ff0>, <b>, <i>,
// <u>, <s>, <size=120%>, <mark=#ff000044>, <alpha=#80>, <cspace=2>, <sprite=...> and so on.
//
// Effects (ours, not built in): <wave>, <shake>, <rainbow>. They are shorthand for
// <link="wave"> etc., and a link can combine them: <link="wave rainbow">. Links do not
// nest, so put both names in one link instead of nesting two effect tags.
//
// The reveal never cuts the string. The whole line, tags included, is in the Label from
// the start and the glyphs not reached yet are drawn transparent. That way a tag is
// never shown half-typed, and words do not jump to the next line while they type.
public class RichTextTyper
{
    static readonly Regex EffectTag = new(@"<(/?)(wave|shake|rainbow)>", RegexOptions.IgnoreCase);
    static readonly Regex AnyTag = new(@"<[^<>]*>");

    public float WaveAmplitude = 4f;
    public float WaveSpeed = 7f;
    public float WaveSpacing = 0.55f;
    public float ShakeAmplitude = 1.5f;
    public float ShakeRate = 20f;
    public float RainbowSpeed = 0.35f;
    public float RainbowSpacing = 0.06f;

    private readonly TextElement label;
    private string text = string.Empty;
    private int revealed = int.MaxValue;
    private bool hasEffects;

    public RichTextTyper(TextElement label)
    {
        this.label = label;
        label.enableRichText = true;
        label.PostProcessTextVertices = PostProcess;
    }

    // How many characters the reveal has to count through: the text without its tags,
    // which is what the glyphs' textRange indexes into. Refined from the real glyphs
    // once the label has laid the text out.
    public int Length { get; private set; }

    public bool FullyRevealed => revealed >= Length;

    public void Detach()
    {
        label.PostProcessTextVertices = null;
    }

    // Shows the text, revealing the first `visibleCharacters` (all of it by default).
    public void SetText(string value, int visibleCharacters = int.MaxValue)
    {
        text = Prepare(value);
        hasEffects = text.Contains("<link", System.StringComparison.OrdinalIgnoreCase);
        Length = VisibleLength(text);
        label.text = text;
        SetRevealed(visibleCharacters);
    }

    public void SetRevealed(int visibleCharacters)
    {
        if (visibleCharacters == revealed)
        {
            return;
        }

        revealed = visibleCharacters;
        label.MarkDirtyRepaint();
    }

    public void RevealAll()
    {
        SetRevealed(int.MaxValue);
    }

    // Call every frame: effects only move while the label is repainted.
    public void Tick()
    {
        if (hasEffects && label.panel != null)
        {
            label.MarkDirtyRepaint();
        }
    }

    // <wave> -> <link="wave">, </wave> -> </link>
    public static string Prepare(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        return EffectTag.Replace(raw, m =>
            m.Groups[1].Length > 0 ? "</link>" : $"<link=\"{m.Groups[2].Value.ToLowerInvariant()}\">");
    }

    // Characters left once the tags are taken out. A sprite tag draws one glyph.
    public static int VisibleLength(string prepared)
    {
        var length = 0;
        var last = 0;
        foreach (Match tag in AnyTag.Matches(prepared))
        {
            length += tag.Index - last;
            last = tag.Index + tag.Length;

            if (tag.Value.StartsWith("<sprite", System.StringComparison.OrdinalIgnoreCase) ||
                tag.Value.Equals("<br>", System.StringComparison.OrdinalIgnoreCase))
            {
                length++;
            }
        }

        return length + prepared.Length - last;
    }

    void PostProcess(TextElement.GlyphsEnumerable glyphs)
    {
        var time = Time.unscaledTime;
        var end = 0;

        foreach (var glyph in glyphs)
        {
            var index = glyph.textRange.start;
            end = Mathf.Max(end, glyph.textRange.start + glyph.textRange.length);

            // the slice is a view onto the mesh: writes through a copy land in the mesh
            var vertices = glyph.vertices;

            if (index >= revealed)
            {
                for (var i = 0; i < vertices.Length; i++)
                {
                    var v = vertices[i];
                    v.tint.a = 0;
                    vertices[i] = v;
                }

                continue;
            }

            var effects = glyph.linkID;
            if (string.IsNullOrEmpty(effects))
            {
                continue;
            }

            var offset = Vector3.zero;

            if (effects.Contains("wave"))
            {
                // panel space is y-down: negative moves the glyph up
                offset.y -= Mathf.Sin(time * WaveSpeed + index * WaveSpacing) * WaveAmplitude;
            }

            if (effects.Contains("shake"))
            {
                // a new random offset ShakeRate times a second, different per glyph
                var step = Mathf.Floor(time * ShakeRate);
                offset.x += (Hash(index, step, 0) * 2f - 1f) * ShakeAmplitude;
                offset.y += (Hash(index, step, 1) * 2f - 1f) * ShakeAmplitude;
            }

            Color32? rainbow = null;
            if (effects.Contains("rainbow"))
            {
                rainbow = Color.HSVToRGB(Mathf.Repeat(time * RainbowSpeed + index * RainbowSpacing, 1f), 0.6f, 1f);
            }

            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                v.position += offset;
                if (rainbow.HasValue)
                {
                    var c = rainbow.Value;
                    c.a = v.tint.a;
                    v.tint = c;
                }

                vertices[i] = v;
            }
        }

        // the glyphs know the real length better than our tag stripper
        if (end > 0)
        {
            Length = end;
        }
    }

    static float Hash(int index, float step, int axis)
    {
        var h = Mathf.Sin(index * 12.9898f + step * 78.233f + axis * 37.719f) * 43758.5453f;
        return h - Mathf.Floor(h);
    }
}
