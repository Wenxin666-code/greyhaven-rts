using Godot;
using System.Threading.Tasks;

public partial class HarborGame
{
    // --verify-ui --language-only on the isolated test desktop.
    private async Task CheckEnglishScreens()
    {
        // Use a separate file, never a player's settings.
        const string temporary = "user://verify-language.cfg";
        using var saved = new ConfigFile();
        Expect(SaveControlsConfig(temporary) == Error.Ok && saved.Load(temporary) == Error.Ok,
            "Language preferences round trip");
        GameText.English = false;
        ApplyPreferences(saved);
        Expect(GameText.English, "English is restored on startup");
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(temporary));
        Expect(launchChapterButton.Text == "Start mission" &&
            GameText.Local("行动成功\n用时 36:10  /  存活部队 62") == "Mission complete\nTime 36:10  /  Survivors 62",
            "Mission launch and debrief statistics");
        async Task Check(string name)
        {
            await SaveFrame("en-" + name);
            foreach (var (node, _) in Copies)
            {
                if (!IsInstanceValid(node) || !node.IsVisibleInTree() || node == chineseButton) continue;
                string text = node switch
                {
                    Label label => label.Text, RichTextLabel rich => rich.Text,
                    Button button => button.Text, _ => ""
                };
                Expect(!GameText.HasChinese(text), name + " contains Chinese: " + text);
                Expect(!GameText.HasChinese(node.TooltipText), name + " tooltip: " + node.TooltipText);
                if (node is RichTextLabel paragraph && !paragraph.ScrollActive && paragraph.GetContentHeight() > paragraph.Size.Y + 2)
                    GD.Print($"Check fit: {name} {paragraph.GetContentHeight()} / {paragraph.Size.Y} {text}");
            }
        }
        OpenFront(FrontPage.Menu);
        await Check("menu");
        OpenArchive();
        await Check("archive");
        OpenFront(FrontPage.Rules);
        for (int page = 0; page < manualPages.Length; page++)
        {
            ShowManualPage(page);
            await Check("manual" + page);
        }
        OpenSettings();
        OpenKeyboard();
        await Check("keys");
        CloseKeyboard();
        foreach (var chapter in CampaignChapter.Playable)
        {
            BeginChapter(chapter);
            focused = false;
            for (int i = 0; i < 120; i++) Simulate(1f / 30);
            UpdateInterface();
            await Check(chapter.SaveId + "-opening");
            SkipOpening();
            UpdateInterface();
            await Check(chapter.SaveId + "-battle");
            SetPaused(true);
            await Check(chapter.SaveId + "-pause");
            SetDiplomacy(true);
            await Check(chapter.SaveId + "-factions");
            SetDiplomacy(false);
            SetPaused(false);
            ReturnToMissions();
        }
    }
}
