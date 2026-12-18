using Godot;
using Greyhaven;
using System;

public partial class HarborGame
{
    private const int RadioInset = 96;
    private const int RadioWidth = 880 + RadioInset;
    private RadioPortrait fieldFace, replyFace, scoutRadio, messageFace, lessonFace, orderFace;
    private RichTextLabel replyText, scoutText;
    private ColorRect radioEdge, replyDivider, scoutDivider;

    private void MakeFieldRadio()
    {
        fieldRadio = Strip(ui, "#202c32f5", "#ac925f");
        radioEdge = Accent(fieldRadio, 1, 10, 4, 84);
        fieldFace = RadioPortrait.Mount(fieldRadio, view.Art);
        fieldRadioSpeaker = Bold(fieldRadio, ChapterSequence.Speaker, 15 + RadioInset, 10, 590, 21, 15);
        fieldRadioSpeaker.Modulate = Gold;
        fieldRadioText = Paragraph(fieldRadio, 15 + RadioInset, 37, 850, 56, 18);
        replyDivider = Accent(fieldRadio, 10, 86, RadioWidth - 24, 1, new Color("#647064"));
        replyFace = RadioPortrait.Mount(fieldRadio, view.Art);
        replyText = Paragraph(fieldRadio, 15 + RadioInset, 93, 850, 56, 18);
        scoutDivider = Accent(fieldRadio, 10, 168, RadioWidth - 24, 1, new Color("#647064"));
        scoutRadio = RadioPortrait.Mount(fieldRadio, view.Art);
        scoutText = Paragraph(fieldRadio, 94, 172, 850, 34, 16);
    }

    private void ResetRadio()
    {
        fieldFace.ResetLine();
        replyFace.ResetLine();
        scoutRadio.ResetLine();
        lessonFace.ResetLine();
        messageFace.ResetLine();
        orderFace.ResetLine();
    }

    private void AdvanceRadio(float delta)
    {
        if (!started || !focused || paused || ReadingArchive) return;
        if (ReadingRoadOrder) { orderFace.Advance(delta); return; }
        fieldFace.Advance(delta);
        replyFace.Advance(delta);
        scoutRadio.Advance(delta);
        lessonFace.Advance(delta);
        messageFace.Advance(delta);
    }

    // Both halves of a Basin contact must stay readable even at high match speeds.
    // Only the speaking portrait animates. Keep the original 14 game-second slot.
    private int ShowFieldRadio(string guidance, bool cinematic)
    {
        int split = !cinematic && world.BasinOperation != null &&
            guidance.StartsWith("许岑：", StringComparison.Ordinal) ? guidance.IndexOf('\n') : -1;
        bool pair = split > 0;
        int recon = pair ? guidance.IndexOf("\n侦察组：", split, StringComparison.Ordinal) : -1;
        scoutRadio.Visible = scoutText.Visible = scoutDivider.Visible = recon > 0;
        replyText.Visible = replyFace.Visible = replyDivider.Visible = pair;
        int height;
        if (pair)
        {
            string first = guidance[..split], answer = guidance[(split + 1)..(recon > 0 ? recon : guidance.Length)];
            var respondent = answer.AsSpan(0, Math.Min(3, answer.Length)) switch
            {
                "陆峥：" => RadioFace.Lu, "顾岚：" => RadioFace.Gu, "梁绍：" => RadioFace.Liang,
                "方苓：" => RadioFace.Fang, "魏廷：" => RadioFace.Wei, _ => RadioFace.Receiver
            };
            const float duration = Campaign.ContactNoticeSeconds;
            float firstSeconds = Math.Clamp(duration * split / guidance.Length, 4f, 7f);
            float left = world.StoryNoticeUntil - world.Time;
            bool answering = left <= duration - firstSeconds;
            bool reporting = recon > 0 && left <= 3.5f;
            WriteCopy(fieldRadioSpeaker, "无线电");
            Position(fieldRadioSpeaker, 94, 8, 410, 21);
            float rate = MatchTempo.DefaultRate * multiplier;
            fieldFace.Present(RadioFace.Xu, first, !answering, (left - (duration - firstSeconds)) / rate);
            replyFace.Present(respondent, answer, answering && !reporting, (left - (recon > 0 ? 3.5f : 0)) / rate);
            Position(fieldFace, 11, 8, 68, 68);
            int top = Math.Max(84, TextBlock(fieldRadioText, first, 94, 32) + 42);
            replyDivider.Position = new Vector2(10, top);
            int replyHeight = TextBlock(replyText, answer, 94, top + 12);
            height = top + Math.Max(84, replyHeight + 20);
            Position(replyFace, 11, top + (height - top - 68) / 2, 68, 68);
            replyText.Position = new Vector2(94, top + (height - top - replyHeight) / 2);
            if (recon > 0)
            {
                // Scouts report as a group. Don't put their words in the other commander's mouth.
                string report = guidance[(recon + 1)..];
                scoutDivider.Position = new Vector2(10, height);
                scoutRadio.Present(RadioFace.Receiver, report, reporting);
                Position(scoutRadio, 24, height + 5, 42, 42);
                height += Math.Max(52, TextBlock(scoutText, report, 94, height + 13) + 20);
            }
        }
        else
        {
            bool liang = !cinematic && world.ShimenMission && guidance.StartsWith("梁绍：", StringComparison.Ordinal);
            bool scripted = cinematic || world.HighlandMission;
            var voice = scripted ? sequence.Voice : liang ? RadioFace.Liang : RadioFace.Xu;
            WriteCopy(fieldRadioSpeaker, scripted ? sequence.RadioSpeaker :
                liang ? "无线电 · 铁轨运输卫队" : ChapterSequence.Speaker);
            Position(fieldRadioSpeaker, 15 + RadioInset, 10, 590, 21);
            fieldFace.Present(voice, guidance, seconds: scripted ? sequence.CaptionSecondsLeft : float.PositiveInfinity);
            height = Math.Max(104, TextBlock(fieldRadioText, guidance, 15 + RadioInset, 37) + 46);
            Position(fieldFace, 10, (height - 88) / 2, 88, 88);
        }
        radioEdge.Size = new Vector2(4, height - 20);
        Position(fieldRadio, 16, cinematic ? 62 : 12, RadioWidth, height);
        return height;
    }

    private static int TextBlock(RichTextLabel label, string words, int x, int y)
    {
        ColorParagraph(label, words);
        Position(label, x, y, RadioWidth - x - 15, 220);
        int height = label.GetContentHeight() + 6;
        label.Size = new Vector2(label.Size.X, height);
        return height;
    }
}
