using Godot;
using System;

public partial class HarborGame
{
    private Control settingsPanel;
    private Button settingsEntry;
    private Button[] defaultSpeedButtons;
    private Button[] masterVolumeButtons, combatVolumeButtons, commandVolumeButtons, sceneVolumeButtons, musicVolumeButtons;
    private int masterVolume = 100;
    private int combatVolume = 75, commandVolume = 75, sceneVolume = 75, musicVolume = 50;
    private Button fullscreenButton, windowedButton;
    private Button edgeScrollOnButton, edgeScrollOffButton;
    private Label settingsStatus;
    private int defaultSpeed = 1;
    private bool fullscreenPreferred = true;
    private bool edgeScrollEnabled = true;

    private void LoadPreferences()
    {
        GameText.English = false;
        if (!chapterSavesEnabled)
        {
            defaultSpeed = 1;
            fullscreenPreferred = true;
            edgeScrollEnabled = true;
            return;
        }
        using var stored = new ConfigFile();
        if (stored.Load(BindingsPath) != Error.Ok) return;
        ApplyPreferences(stored);
    }

    private void ApplyPreferences(ConfigFile stored)
    {
        GameText.English = stored.GetValue("settings", "language", "zh_CN").AsString() == "en";
        masterVolume = Math.Clamp((int)(long)stored.GetValue("settings", "master_volume", 100L), 0, 100);
        combatVolume = Math.Clamp((int)(long)stored.GetValue("settings", "combat_volume", 75L), 0, 100);
        commandVolume = Math.Clamp((int)(long)stored.GetValue("settings", "command_volume", 75L), 0, 100);
        sceneVolume = Math.Clamp((int)(long)stored.GetValue("settings", "scene_volume", 75L), 0, 100);
        musicVolume = Math.Clamp((int)(long)stored.GetValue("settings", "music_volume", 50L), 0, 100);
        defaultSpeed = Math.Clamp((int)(long)stored.GetValue("settings", "default_speed", 1L), 1, 4);
        fullscreenPreferred = (bool)stored.GetValue("settings", "fullscreen", true);
        edgeScrollEnabled = (bool)stored.GetValue("settings", "edge_scroll", true);
    }

    private Error SaveControlsConfig(string path = BindingsPath)
    {
        using var stored = new ConfigFile();
        foreach (var pair in bindings)
            stored.SetValue("bindings", pair.Key.ToString(), (long)pair.Value);
        stored.SetValue("settings", "default_speed", (long)defaultSpeed);
        stored.SetValue("settings", "language", GameText.English ? "en" : "zh_CN");
        stored.SetValue("settings", "master_volume", (long)masterVolume);
        stored.SetValue("settings", "combat_volume", (long)combatVolume);
        stored.SetValue("settings", "command_volume", (long)commandVolume);
        stored.SetValue("settings", "scene_volume", (long)sceneVolume);
        stored.SetValue("settings", "music_volume", (long)musicVolume);
        stored.SetValue("settings", "fullscreen", fullscreenPreferred);
        stored.SetValue("settings", "edge_scroll", edgeScrollEnabled);
        return stored.Save(path);
    }

    private void SavePreferences(string notice)
    {
        if (chapterSavesEnabled && SaveControlsConfig() != Error.Ok)
            WriteCopy(settingsStatus, "无法保存设置。");
        else
            WriteCopy(settingsStatus, notice);
        RefreshSettingsPanel();
    }

    private void SetMasterVolume(int percent)
    {
        masterVolume = percent;
        AudioServer.SetBusMute(0, percent == 0);
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Math.Max(.001f, percent / 100f)));
    }

    private void MakeSettings(Control front)
    {
        settingsPanel = Page(front);
        Bold(settingsPanel, "设置", 58, 79, 420, 65, 44);
        Bold(settingsPanel, "SETTINGS   /   GREYHAVEN", 61, 145, 420, 26, 14).Modulate = Gold;

        var card = SteelPanel(settingsPanel, 318, 83, 1082, 649);
        Accent(card, 0, 0, 6, 65);
        Bold(card, "常规与控制", 29, 16, 600, 42, 28);
        settingsStatus = LabelAt(card, "", 680, 24, 366, 28, 14);
        settingsStatus.HorizontalAlignment = HorizontalAlignment.Right;
        settingsStatus.Modulate = Teal;

        // Row 1: Default battle speed
        Accent(card, 30, 68, 1016, 1, new Color("#506165"));
        Bold(card, "默认对局速度", 34, 78, 400, 30, 20).Modulate = Gold;
        LabelAt(card, "新开行动时采用的默认倍速，对局中仍可在暂停菜单调整。", 34, 106, 660, 26, 15).Modulate = Dim;
        string language = uiBold.HasChar('语') && uiBold.HasChar('言') ? "语言 / Language" : "界面文字 / Language";
        Bold(card, language, 718, 78, 328, 30, 20).Modulate = Gold;
        chineseButton = AddButton(card, "简体中文", 718, 139, 156, 38, () => SelectLanguage(false));
        englishButton = AddButton(card, "English", 890, 139, 156, 38, () => SelectLanguage(true));
        defaultSpeedButtons = new Button[4];
        for (int i = 0; i < defaultSpeedButtons.Length; i++)
        {
            int rate = i + 1;
            defaultSpeedButtons[i] = AddButton(card, rate + "×", 34 + i * 168, 139, 152, 38, () => SetDefaultSpeed(rate));
        }

        // Row 2: Display mode
        Accent(card, 30, 194, 1016, 1, new Color("#506165"));
        Bold(card, "显示模式", 34, 204, 400, 30, 20).Modulate = Gold;
        LabelAt(card, "切换全屏或窗口显示，快捷键 F11 或 Alt+Enter。", 34, 232, 960, 26, 15).Modulate = Dim;
        fullscreenButton = AddButton(card, "全屏", 34, 265, 180, 38, () => SetWindowPreference(true));
        windowedButton = AddButton(card, "窗口", 230, 265, 180, 38, () => SetWindowPreference(false));

        // Row 3: controls
        Accent(card, 30, 320, 1016, 1, new Color("#506165"));
        Bold(card, "边缘滚屏", 34, 330, 400, 30, 20).Modulate = Gold;
        LabelAt(card, "鼠标移到画面边缘时移动镜头，关闭后仍可用右键拖动或方向键。", 34, 358, 490, 26, 15).Modulate = Dim;
        edgeScrollOnButton = AddButton(card, "开启", 34, 391, 180, 38, () => SetEdgeScroll(true));
        edgeScrollOffButton = AddButton(card, "关闭", 230, 391, 180, 38, () => SetEdgeScroll(false));

        Bold(card, "键盘与鼠标", 556, 330, 400, 30, 20).Modulate = Gold;
        LabelAt(card, "自定义战场快捷键，与对局内 Esc 暂停菜单共用同一套按键配置。", 556, 358, 490, 26, 15).Modulate = Dim;
        AddButton(card, "修改快捷键", 556, 391, 260, 38, OpenKeyboard);

        Accent(card, 30, 446, 1016, 1, new Color("#506165"));
        Button[] VolumeRow(string title, int x, int y, Action<int> apply, bool master = false)
        {
            Bold(card, title, x, y+4, 154, 32, 18).Modulate = Gold;
            var buttons = new Button[master ? 11 : 5];
            int pitch = master ? 78 : 68;
            for (int i = 0; i < buttons.Length; i++)
            {
                int amount = i * (master ? 10 : 25);
                buttons[i] = AddButton(card, amount == 0 ? "关闭" : amount + "%",
                    x + 154 + i * pitch, y, pitch - 4, 40, () => { apply(amount); SavePreferences(""); }, 15);
            }
            return buttons;
        }
        masterVolumeButtons = VolumeRow("主音量", 34, 467, SetMasterVolume, master:true);
        combatVolumeButtons = VolumeRow("战斗音效", 34, 529, amount =>
        {
            combatVolume = amount;
            battleAudio?.SetVolume(amount / 100f);
        });
        commandVolumeButtons = VolumeRow("指令与提示音效", 556, 529, amount =>
        {
            commandVolume = amount;
            commandAudio?.SetVolume(amount);
            Feedback("select");
        });
        sceneVolumeButtons = VolumeRow("环境与演出音效", 34, 584, amount =>
        {
            sceneVolume = amount;
            sceneAudio?.SetVolume(amount);
        });
        musicVolumeButtons = VolumeRow("背景音乐", 556, 584, amount =>
        {
            musicVolume = amount;
            music?.SetVolume(amount);
        });

        AddButton(settingsPanel, "恢复默认设置", 64, 622, 220, 44, ResetDefaultSettings);
        AddButton(settingsPanel, "‹  返回主界面", 64, 678, 220, 44, () => OpenFront(FrontPage.Menu));
        RefreshSettingsPanel();
    }

    private void OpenSettings()
    {
        if (DisplayServer.GetName() != "headless")
            fullscreenPreferred = GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
        WriteCopy(settingsStatus, "");
        RefreshSettingsPanel();
        OpenFront(FrontPage.Settings);
    }

    private void RefreshSettingsPanel()
    {
        if (settingsPanel == null) return;
        SetLit(chineseButton, !GameText.English);
        SetLit(englishButton, GameText.English);
        for (int i = 0; i < masterVolumeButtons.Length; i++)
            SetLit(masterVolumeButtons[i], masterVolume == i * 10);
        for (int i = 0; i < combatVolumeButtons.Length; i++)
        {
            SetLit(combatVolumeButtons[i], combatVolume == i * 25);
            SetLit(commandVolumeButtons[i], commandVolume == i * 25);
            SetLit(sceneVolumeButtons[i], sceneVolume == i * 25);
            SetLit(musicVolumeButtons[i], musicVolume == i * 25);
        }
        for (int i = 0; i < defaultSpeedButtons.Length; i++)
            SetLit(defaultSpeedButtons[i], defaultSpeed == i + 1);
        bool fullscreen = DisplayServer.GetName() == "headless"
            ? fullscreenPreferred
            : GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
        SetLit(fullscreenButton, fullscreen);
        SetLit(windowedButton, !fullscreen);
        SetLit(edgeScrollOnButton, edgeScrollEnabled);
        SetLit(edgeScrollOffButton, !edgeScrollEnabled);
    }

    private void SetDefaultSpeed(int rate)
    {
        defaultSpeed = Math.Clamp(rate, 1, 4);
        multiplier = defaultSpeed;
        SavePreferences($"默认对局速度已设为 {defaultSpeed}×。");
    }

    private void SetWindowPreference(bool fullscreen)
    {
        fullscreenPreferred = fullscreen;
        if (DisplayServer.GetName() != "headless")
            GetWindow().Mode = fullscreen ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        SavePreferences(fullscreen ? "已切换为全屏显示。" : "已切换为窗口显示。");
    }

    private void SetEdgeScroll(bool enabled)
    {
        edgeScrollEnabled = enabled;
        edgeDwell = 0;
        SavePreferences(enabled ? "边缘滚屏已开启。" : "边缘滚屏已关闭。");
    }

    private void ResetDefaultSettings()
    {
        SetMasterVolume(100);
        combatVolume = 75;
        commandVolume = 75;
        sceneVolume = 75;
        musicVolume = 50;
        music?.SetVolume(musicVolume);
        sceneAudio?.SetVolume(sceneVolume);
        commandAudio?.SetVolume(commandVolume);
        battleAudio?.SetVolume(.75f);
        defaultSpeed = 1;
        multiplier = 1;
        edgeScrollEnabled = true;
        fullscreenPreferred = true;
        foreach (var spec in ConfigurableKeys) bindings[spec.Key] = spec.Key;
        if (DisplayServer.GetName() != "headless")
            GetWindow().Mode = Window.ModeEnum.Fullscreen;
        SavePreferences("已恢复默认设置。");
    }
}
