using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Crownless.Simulation.Saving;
using Godot;

namespace Crownless;

/// <summary>Pages of the menu.</summary>
public enum MenuPage
{
    Main,
    Save,
    Load,
    Settings,
    Controls,
    Licenses,
}

/// <summary>Main menu, and menu during a game. Darkens the game and catches all clicks.</summary>
public partial class MenuPanel : ColorRect
{
    private const int ButtonWidth = 320;
    private const int ListWidth = 520;

    private readonly Label _error = new() { Visible = false };
    private VBoxContainer _rows = null!;
    private bool _isTitle;
    private SaveStore _saves = null!;

    /// <summary>The slot that asks whether it may be overwritten.</summary>
    private SaveFile? _overwritten;

    public event Action? CloseChosen;
    public event Action? NewGameChosen;
    public event Action? TitleChosen;
    public event Action? QuitChosen;
    public event Action? LanguageChosen;
    public event Action? FullscreenToggled;
    public event Action? VolumeChanged;
    public event Action<SaveFile>? SaveChosen;
    public event Action<SaveFile>? LoadChosen;

    public MenuPage Page { get; private set; }

    public override void _Ready()
    {
        _rows = Ui.AddOverlay(this);
        _error.AddThemeColorOverride("font_color", Ui.DangerColor);
    }

    /// <param name="isTitle">The main menu before a game, not the one during a game.</param>
    public void Open(SaveStore saves, bool isTitle, MenuPage page = MenuPage.Main)
    {
        _saves = saves;
        _isTitle = isTitle;
        // The village behind the main menu is there to be looked at.
        Color = new Color(0, 0, 0, isTitle ? 0.3f : 0.6f);
        Visible = true;
        Show(page);
    }

    /// <returns>False if the main page is already open.</returns>
    public bool GoBack()
    {
        if (Page == MenuPage.Main) return false;
        Show(MenuPage.Main);
        return true;
    }

    public void ShowError(string text)
    {
        _error.Text = text;
        _error.Visible = true;
    }

    /// <summary>Builds a page anew.</summary>
    private void Show(MenuPage page)
    {
        Page = page;
        foreach (Node child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            if (child != _error) child.QueueFree();
        }
        _error.Visible = false;
        switch (page)
        {
            case MenuPage.Main: ShowMain(); break;
            case MenuPage.Save: ShowSaves(isSaving: true); break;
            case MenuPage.Load: ShowSaves(isSaving: false); break;
            case MenuPage.Settings: ShowSettings(); break;
            case MenuPage.Controls: ShowControls(); break;
            case MenuPage.Licenses: ShowLicenses(); break;
        }
        _rows.AddChild(_error);
        if (page != MenuPage.Main) AddWideButton(L.T("Back")).Pressed += () => Show(MenuPage.Main);
    }

    private void ShowMain()
    {
        Label title = Ui.AddTitle(_rows, "Crownless");
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.AddThemeFontSizeOverride("font_size", Style.TitleSize * (_isTitle ? 3 : 2));
        if (_isTitle)
        {
            Label motto = Ui.AddLabel(_rows);
            motto.Text = L.T("From a campfire to a kingdom");
            motto.HorizontalAlignment = HorizontalAlignment.Center;
            if (_saves.Newest is { } newest) AddWideButton(L.T("Continue")).Pressed += () => LoadChosen?.Invoke(newest);
        }
        else
        {
            AddWideButton(L.T("Back to the game")).Pressed += () => CloseChosen?.Invoke();
            AddWideButton(L.T("Save game")).Pressed += () => Show(MenuPage.Save);
        }
        AddWideButton(L.T("Load game")).Pressed += () => Show(MenuPage.Load);
        AddWideButton(L.T("New game")).Pressed += () => NewGameChosen?.Invoke();
        AddWideButton(L.T("Settings")).Pressed += () => Show(MenuPage.Settings);
        AddWideButton(L.T("Controls")).Pressed += () => Show(MenuPage.Controls);
        AddWideButton(L.T("Licences")).Pressed += () => Show(MenuPage.Licenses);
        if (!_isTitle) AddWideButton(L.T("Main menu")).Pressed += () => TitleChosen?.Invoke();
        AddWideButton(L.T("Quit")).Pressed += () => QuitChosen?.Invoke();
        if (!_isTitle) return;
        Label version = Ui.AddLabel(_rows);
        version.Text = L.F($"Version {ProjectSettings.GetSetting("application/config/version").AsString()}");
        version.HorizontalAlignment = HorizontalAlignment.Center;
        version.Modulate = new Color(1, 1, 1, 0.6f);
    }

    private void ShowSaves(bool isSaving)
    {
        Ui.AddTitle(_rows, isSaving ? L.T("Save game") : L.T("Load game"));
        IEnumerable<SaveFile> files = isSaving ? _saves.Slots : _saves.Slots.Prepend(_saves.Auto).Prepend(_saves.Quick);
        foreach (SaveFile file in files)
        {
            SaveSummary? summary = file.ReadSummary();
            string content = file.SavedAt is not { } time ? L.T("empty")
                : summary is null ? L.T("not readable")
                : L.F($"Year {summary.Date.Year}, {Texts.Name(summary.Date.Season)}   {summary.Leader}, residents: {summary.Residents}   ({time:g})");
            Button button = Ui.AddButton(_rows, isSaving && file == _overwritten ? L.F($"{Describe(file)}: click again to overwrite") : $"{Describe(file)}: {content}");
            button.CustomMinimumSize = new Vector2(ListWidth, 34);
            button.Alignment = HorizontalAlignment.Left;
            button.Disabled = !isSaving && summary is null;
            button.Pressed += () =>
            {
                if (!isSaving) LoadChosen?.Invoke(file);
                else if (file.SavedAt is null || file == _overwritten)
                {
                    _overwritten = null;
                    SaveChosen?.Invoke(file);
                }
                else
                {
                    _overwritten = file;
                    Show(MenuPage.Save);
                }
            };
        }
        if (isSaving) return;
        _overwritten = null;
        Label note = Ui.AddLabel(_rows);
        note.Text = L.T("The game saves itself at the start of every season and when you leave.");
    }

    private string Describe(SaveFile file) => file == _saves.Quick ? L.T("Quick save (F5)") : file == _saves.Auto ? L.T("Automatic") : L.F($"Slot {file.Number}");

    private void ShowSettings()
    {
        Ui.AddTitle(_rows, L.T("Settings"));
        // Names the other language in its own words, so that everyone finds the way back.
        AddWideButton(L.Language == L.German ? "Sprache: Deutsch   (switch to English)" : "Language: English   (auf Deutsch umstellen)").Pressed += () => LanguageChosen?.Invoke();
        Button fullscreen = AddWideButton(Settings.IsFullscreen ? L.T("Fullscreen: on") : L.T("Fullscreen: off"));
        fullscreen.Pressed += () =>
        {
            FullscreenToggled?.Invoke();
            Show(MenuPage.Settings);
        };
        AddWideButton(Settings.HasNights ? L.T("Day and night: on") : L.T("Day and night: off")).Pressed += () =>
        {
            Settings.SetNights(!Settings.HasNights);
            Show(MenuPage.Settings);
        };
        AddSlider(L.T("Music"), Settings.Music, Settings.SetMusic);
        AddSlider(L.T("Sounds"), Settings.Sounds, Settings.SetSounds);
    }

    private void AddSlider(string name, float value, Action<float> change)
    {
        var row = new HBoxContainer();
        Label label = Ui.AddLabel(row);
        label.Text = name;
        label.CustomMinimumSize = new Vector2(90, 0);
        var slider = new HSlider { Name = "Volume", MaxValue = 1, Step = 0.05, Value = value, FocusMode = FocusModeEnum.None };
        slider.CustomMinimumSize = new Vector2(ButtonWidth - 150, 24);
        slider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(slider);
        Label percent = Ui.AddLabel(row);
        percent.CustomMinimumSize = new Vector2(56, 0);
        percent.HorizontalAlignment = HorizontalAlignment.Right;
        percent.Text = $"{value * 100:F0} %";
        slider.ValueChanged += chosen =>
        {
            change((float)chosen);
            percent.Text = $"{chosen * 100:F0} %";
            VolumeChanged?.Invoke();
        };
        _rows.AddChild(row);
    }

    private void ShowControls()
    {
        Ui.AddTitle(_rows, L.T("Controls"));
        var table = new GridContainer { Columns = 2 };
        table.AddThemeConstantOverride("h_separation", 24);
        _rows.AddChild(table);
        foreach ((string key, string effect) in new[]
        {
            (L.T("Click"), L.T("Inspect people, buildings and villages")),
            (L.T("Right click"), L.T("Send your leader or the selected squad, or attack")),
            (L.T("W A S D, arrow keys, right drag"), L.T("Move the view")),
            (L.T("Mouse wheel"), L.T("Zoom")),
            ("H", L.T("Back to your village")),
            (L.T("Space"), L.T("Pause")),
            ("1, 2, 3", L.T("Speed")),
            ("B, V, T, R, C", L.T("Build, village, troops, realm, chronicle")),
            ("G, K", L.T("Goals, overview map")),
            ("M", L.T("Alarm and all-clear")),
            (L.T("Shift"), L.T("Place several buildings in a row")),
            ("F5, F9", L.T("Save, load")),
            ("N", L.T("New world")),
            ("Esc", L.T("Cancel, close, menu")),
        })
        {
            Label name = Ui.AddLabel(table);
            name.Text = key;
            name.AddThemeColorOverride("font_color", Style.Gold);
            Ui.AddLabel(table).Text = effect;
        }
    }

    private void ShowLicenses()
    {
        Ui.AddTitle(_rows, L.T("Licences"));
        Label note = Ui.AddLabel(_rows);
        note.Text = L.T("The pictures were made with PixelLab (AI) or are drawn by the game, all music and sounds are created by the game.\nThe game stores everything on your computer and transmits nothing.");
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(760, 0);
        var text = new TextEdit { Editable = false, Text = CollectLicenses(), WrapMode = TextEdit.LineWrappingMode.Boundary, FocusMode = FocusModeEnum.Click };
        text.CustomMinimumSize = new Vector2(760, 380);
        text.AddThemeFontOverride("font", Style.ThinFont);
        _rows.AddChild(text);
    }

    /// <summary>Licence texts have to be shown in their original wording. The engine knows those of all its parts.</summary>
    private static string CollectLicenses()
    {
        var text = new StringBuilder("This game uses Godot Engine, available under the following license:\n\n");
        text.AppendLine(Engine.GetLicenseText().Trim());
        text.AppendLine("\nIt also uses .NET, Copyright (c) .NET Foundation and Contributors, available under the same terms (MIT License).");
        text.AppendLine("\nFont of the headings: Crownless Title, based on Pixtura12 by eishiya, changed: umlauts added. SIL Open Font License 1.1:\n");
        text.AppendLine(FileAccess.GetFileAsString("res://assets/fonts/OFL.txt").Trim());
        text.AppendLine("\nFont of all other texts: Pixel Operator by Jayvee Enaguas (HarvettFox96), dedicated to the public domain (CC0 1.0).");
        text.AppendLine("\n\nParts of the engine\n");
        foreach (Godot.Collections.Dictionary part in Engine.GetCopyrightInfo())
        {
            foreach (Godot.Collections.Dictionary piece in part["parts"].AsGodotArray<Godot.Collections.Dictionary>())
            {
                string owners = string.Join(", ", piece["copyright"].AsStringArray());
                text.AppendLine($"{part["name"].AsString()}: Copyright {owners} ({piece["license"].AsString()})");
            }
        }
        foreach ((Variant name, Variant license) in Engine.GetLicenseInfo()) text.AppendLine($"\n\n{name.AsString()}\n\n{license.AsString().Trim()}");
        return text.ToString();
    }

    private Button AddWideButton(string text)
    {
        Button button = Ui.AddButton(_rows, text);
        button.CustomMinimumSize = new Vector2(ButtonWidth, 36);
        return button;
    }
}
