using Godot;
using System;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

public partial class HarborGame
{
    private Button chineseButton, englishButton;

    private static readonly Regex EnglishFactionNames = new(
        @"\b(?:(?<joint>(?:Coastal )?Joint Logistics Command|Vanguard)|" +
        @"(?<north>Northern Garrison)|(?<mine>Baishi(?: Mine Guard| Guard)?)|" +
        @"(?<rail>Rail Guard)|(?<south>South Bank(?: Defense Force)?)|(?<border>Frontier Brigade))\b");

    // Keep the source, not a reverse dictionary: several Chinese labels share
    // an English translation. A released page must not keep its controls alive.
    private sealed class Copy
    {
        public string Source, Hint;
        public bool? OnPaper;
        public int FontSize;
    }

    private static readonly ConditionalWeakTable<Control, Copy> Copies = new();

    private void SelectLanguage(bool english)
    {
        GameText.English = english;
        GetWindow().Title = GameText.Local("断线前沿");
        foreach (var (node, copy) in Copies)
        {
            if (!IsInstanceValid(node)) continue;
            if (copy.Source != null) RenderCopy(node, copy);
            if (copy.Hint != null) node.TooltipText = GameText.Local(copy.Hint);
        }
        SavePreferences("");
    }

    private static void Tip(Control node, string source)
    {
        var copy = Copies.GetOrCreateValue(node);
        if (copy.Hint == source) return;
        copy.Hint = source;
        node.TooltipText = GameText.Local(source);
    }

    private static void WriteCopy(Control node, string source, bool? onPaper = null)
    {
        var copy = Copies.GetOrCreateValue(node);
        source ??= "";
        if (copy.Source == source && copy.OnPaper == onPaper) return;
        copy.Source = source;
        copy.OnPaper = onPaper;
        RenderCopy(node, copy);
    }

    private static void RenderCopy(Control node, Copy copy)
    {
        var text = GameText.Local(copy.Source);
        if (node is RichTextLabel rich)
        {
            rich.AutowrapMode = GameText.English || rich.ScrollActive
                ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Arbitrary;
            if (copy.OnPaper is bool paper) text = FactionText(text, paper);
            rich.Text = text;
            return;
        }
        if (GameText.English && GameText.HasChinese(copy.Source))
        {
            if (copy.FontSize == 0) copy.FontSize = node.GetThemeFontSize("font_size");
            float width = node.Size.X - (node is Button ? (node.Size.X < 60 ? 7 : 20) : 2);
            int size = copy.FontSize;
            var font = node.GetThemeFont("font");
            float measured = font.GetMultilineStringSize(text, fontSize: size).X;
            if (measured > width && width > 0)
                size = Math.Min(size, Math.Max(10, (int)(size * width / measured)));
            node.AddThemeFontSizeOverride("font_size", size);
        }
        else if (copy.FontSize != 0)
        {
            node.AddThemeFontSizeOverride("font_size", copy.FontSize);
            copy.FontSize = 0;
        }
        if (node is Label label) label.Text = text;
        else if (node is Button button) button.Text = text;
    }

    // Briefings have fixed space between the map and action buttons. In-game
    // radio panels instead grow vertically and keep their full font size.
    private static void BriefParagraph(RichTextLabel label, string source, int size)
    {
        ColorParagraph(label, source);
        label.AddThemeFontSizeOverride("normal_font_size", size);
        if (!GameText.English) return;
        while (size > 11 && label.GetContentHeight() > label.Size.Y)
            label.AddThemeFontSizeOverride("normal_font_size", --size);
    }
}
