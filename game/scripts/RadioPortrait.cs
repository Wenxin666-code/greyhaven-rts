using Godot;
using System;
using System.Collections.Generic;

// Row order in the two radio exposure sheets. Keep identity independent of
// in-game team numbers (the railway guard changes sides between chapters).
internal enum RadioFace { Xu, Liang, Lu, Gu, Fang, Wei, Guard, Receiver, He }

internal partial class RadioPortrait : Control
{
    private static readonly Color Rim = new("#ac925f"), Inset = new("#101b20"), Lamp = new("#f0bd62");
    private Texture2D sheet, deputy;
    private string line;
    private readonly List<float> sentences = new();
    private int sentence, signal;
    private float elapsed;
    private bool active;
    internal RadioFace Face { get; private set; }
    internal RadioFace? Transmitting =>
        active && line != null && sentence < sentences.Count && IsVisibleInTree() ? Face : null;
    internal bool MouthOpen { get; private set; }

    internal static RadioPortrait Mount(Control panel, BattleArt art, int y = 8)
    {
        var portrait = new RadioPortrait
        {
            sheet = art.Static("radio-faces.png"), deputy = art.Static("radio-he.png"), MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Position = new Vector2(10, y), Size = Vector2.One * 88
        };
        panel.AddChild(portrait);
        return portrait;
    }

    internal void ResetLine() => line = null;

    internal void Present(RadioFace face, string words, bool speaking = true, float seconds = float.PositiveInfinity)
    {
        if (Face == face && line == words && active == speaking) return;
        Face = face;
        line = words;
        active = speaking;
        sentence = signal = 0;
        elapsed = 0;
        MouthOpen = false;
        sentences.Clear();
        if (speaking) TimeSentences(words, seconds);
        QueueRedraw();
    }

    private void TimeSentences(string words, float seconds)
    {
        // Speaker labels and punctuation-only replies (notably Wei Ting's) are silent.
        int start = words.Length >= 3 && words[2] == '：' ? 3 : 0;
        int letters = 0, total = 0;
        for (int i = start; i < words.Length; i++)
        {
            char ch = words[i];
            if (char.IsLetterOrDigit(ch)) letters++;
            bool end = i == words.Length - 1 || ch is '。' or '！' or '？' or '!' or '?' or '…' or '.' or '\n';
            if (!end || letters == 0) continue;
            sentences.Add(letters);
            total += letters;
            letters = 0;
        }
        if (total == 0) return;

        // Give even a short opening sentence a distinct beat. If a radio slot is
        // very short, let it cut off the animation rather than speeding it up.
        const float beat = .78f;
        float perLetter = Math.Clamp((seconds - .1f - beat * sentences.Count) / total, 0, .14f);
        for (int i = 0; i < sentences.Count; i++)
            sentences[i] = beat + sentences[i] * perLetter;
    }

    internal void Advance(float delta)
    {
        // Paused dialogue may be hidden by the pause panel. Advance is suspended
        // then, so resuming the same line does not replay its first sentence.
        if (!IsVisibleInTree()) { ResetLine(); return; }
        if (!active || line == null || sentence >= sentences.Count) return;
        elapsed += delta;
        while (sentence < sentences.Count && elapsed >= sentences[sentence])
        {
            elapsed -= sentences[sentence];
            sentence++;
        }

        bool open = false;
        int level = 0;
        if (sentence < sentences.Count)
        {
            float length = sentences[sentence];
            // One small gesture near the start. The meter carries the rest of the sentence.
            float phase = elapsed / length;
            open = Face != RadioFace.Receiver && elapsed >= .12f && elapsed < Math.Min(1.12f, .30f + length * .32f);
            if (elapsed >= .12f)
                level = phase switch { < .24f => 2, < .52f => 4, < .77f => 3, < .88f => 1, _ => 0 };
        }
        if (MouthOpen == open && signal == level) return;
        MouthOpen = open;
        signal = level;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var box = new Rect2(Vector2.Zero, Size);
        DrawRect(box, Inset);
        DrawRect(box.Grow(-.5f), active ? Rim : new Color("#617170"), false, 1);
        float cell = sheet.GetWidth() / 4f;
        int slot = (int)Face + (MouthOpen ? 8 : 0);
        var frame = new Rect2(new Vector2(slot % 4, slot / 4) * cell, Vector2.One * cell);
        if (Face == RadioFace.He)
        {
            cell = deputy.GetWidth() / 2f;
            frame = new Rect2(MouthOpen ? cell : 0, 0, cell, deputy.GetHeight());
        }
        DrawTextureRectRegion(Face == RadioFace.He ? deputy : sheet, box.Grow(-3), frame, active ? Colors.White : new Color("#c0c6c6"));
        // Brass corner catches and the radio level sit clear of the eyes and mouth.
        for (int i = 0; i < 4; i++)
            DrawRect(new Rect2(i % 2 == 0 ? 1 : Size.X - 8, i < 2 ? 1 : Size.Y - 2, 7, 1), Rim);
        if (!active) return;
        DrawRect(new Rect2(3, Size.Y - 16, 25, 13), new Color("#101b20d8"));
        for (int i = 0; i < 5; i++)
        {
            int h = 3 + i * 2;
            DrawRect(new Rect2(6 + 4*i, Size.Y - 4 - h, 2, h), i < signal ? Lamp : new Color("#61716c"));
        }
    }
}
