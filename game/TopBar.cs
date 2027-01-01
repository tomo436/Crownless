using System;
using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>The bar along the top: date, people, how long supplies last, speed, and below it everything in storage.</summary>
public partial class TopBar : PanelContainer
{
    /// <summary>Below this many days a supply is shown in the colour of danger.</summary>
    private const int FewDays = 3;

    private static readonly Resource[] Order =
    [
        Resource.Wood, Resource.Coal, Resource.Stone, Resource.Iron, Resource.Gold,
        Resource.Grain, Resource.Bread, Resource.Meat, Resource.Salt,
        Resource.Tools, Resource.Swords, Resource.Bows, Resource.Wool, Resource.Clothes,
    ];

    private readonly ProgressBar _season = new() { Name = "Season", MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
    private readonly Dictionary<Resource, Label> _stock = [];
    private readonly Dictionary<GameSpeed, Button> _speedButtons = [];
    private Label _date = null!, _people = null!, _work = null!, _reputation = null!, _food = null!, _heat = null!;
    private Button _alarm = null!;

    public event Action<GameSpeed>? SpeedChosen;
    public event Action? AlarmChosen;
    public event Action? MenuChosen;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Style.CreateStrip());
        SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        var rows = new VBoxContainer();
        AddChild(rows);

        var first = new HBoxContainer();
        first.AddThemeConstantOverride("separation", 18);
        rows.AddChild(first);
        var time = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass, CustomMinimumSize = new Vector2(250, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        time.AddThemeConstantOverride("separation", 2);
        first.AddChild(time);
        _date = Ui.AddLabel(time);
        time.AddChild(_season);
        // The names are there for the checks in tests/Game.
        _people = AddFigure(first, Icons.Get(Symbol.People), L.T("Residents and places to live"));
        _work = AddFigure(first, Icons.Get(Symbol.Build), L.T("Filled workplaces, out of all there are"));
        _reputation = AddFigure(first, Icons.Get(Symbol.Star), L.T("Reputation, out of 100"));
        _food = AddFigure(first, Icons.Get(Symbol.Meal), L.T("How long the food lasts"));
        _heat = AddFigure(first, Icons.Get(Symbol.Flame), L.T("How long the coal lasts for the winter fire"));
        (_date.Name, _people.Name, _work.Name, _reputation.Name, _food.Name, _heat.Name) = ("Figure_Date", "Figure_People", "Figure_Work", "Figure_Reputation", "Figure_Food", "Figure_Heat");

        var buttons = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End };
        first.AddChild(buttons);
        var group = new ButtonGroup();
        AddSpeedButton(buttons, group, L.T("Pause"), L.T("Space"), GameSpeed.Paused);
        AddSpeedButton(buttons, group, "1x", "1", GameSpeed.Normal);
        AddSpeedButton(buttons, group, "2x", "2", GameSpeed.Fast);
        AddSpeedButton(buttons, group, "5x", "3", GameSpeed.VeryFast);
        buttons.AddChild(new VSeparator());
        _alarm = Ui.AddButton(buttons, L.T("Alarm"));
        _alarm.Icon = Icons.Get(Symbol.Bell);
        _alarm.AddThemeColorOverride("font_color", Ui.DangerColor);
        _alarm.TooltipText = L.T("Calls all healthy residents from work and puts them into squads by the fire.") + " (M)";
        _alarm.Pressed += () => AlarmChosen?.Invoke();
        Button menu = Ui.AddButton(buttons, L.T("Menu"));
        menu.Icon = Icons.Get(Symbol.Menu);
        menu.TooltipText = "Esc";
        menu.Pressed += () => MenuChosen?.Invoke();

        var second = new HBoxContainer();
        second.AddThemeConstantOverride("separation", 14);
        rows.AddChild(second);
        foreach (Resource resource in Order)
        {
            Label label = AddFigure(second, Icons.Get(resource), Texts.Name(resource));
            label.Name = $"Stock_{resource}";
            label.CustomMinimumSize = new Vector2(30, 0);
            _stock[resource] = label;
        }
    }

    public void ShowState(GameState game, GameSpeed speed, bool isAlarmed)
    {
        GameDate date = game.Date;
        _date.Text = L.F($"Year {date.Year}, {Texts.Name(date.Season)}, day {date.DayOfSeason} of {GameDate.DaysPerSeason}");
        _season.Value = date.SeasonProgress;
        _people.Text = $"{game.Villagers} / {game.Housing}";
        Warn(_people, game.Villagers > game.Housing);
        (int taken, int slots) = Workplaces.Count(game);
        _work.Text = $"{taken} / {slots}";
        _reputation.Text = $"{game.Reputation:F0}";
        int food = (int)Provisions.DaysOfFood(game), coal = (int)Provisions.DaysOfCoal(game);
        _food.Text = Texts.Days(food);
        Warn(_food, food < FewDays);
        bool needsFire = Climate.NeedsWinterFire(game.Climate);
        _heat.Text = needsFire ? Texts.Days(coal) : L.T("not needed");
        Warn(_heat, needsFire && coal < FewDays);
        foreach ((Resource resource, Label label) in _stock)
        {
            int amount = game.Stock[resource];
            label.Text = amount.ToString();
            label.Modulate = new Color(1, 1, 1, amount == 0 ? 0.5f : 1);
        }
        foreach ((GameSpeed key, Button button) in _speedButtons) button.SetPressedNoSignal(key == speed);
        _alarm.Text = isAlarmed ? L.T("All-clear") : L.T("Alarm");
    }

    private static void Warn(Label label, bool isDangerous) => label.AddThemeColorOverride("font_color", isDangerous ? Ui.DangerColor : Style.Text);

    private static Label AddFigure(Container parent, Texture2D icon, string tooltip)
    {
        var box = new HBoxContainer { TooltipText = tooltip, MouseFilter = MouseFilterEnum.Pass };
        box.AddThemeConstantOverride("separation", 5);
        parent.AddChild(box);
        Icons.Add(box, icon);
        return Ui.AddLabel(box);
    }

    private void AddSpeedButton(Container parent, ButtonGroup group, string text, string key, GameSpeed speed)
    {
        Button button = Ui.AddToggle(parent, text, group);
        button.TooltipText = key;
        button.Pressed += () => SpeedChosen?.Invoke(speed);
        _speedButtons[speed] = button;
    }
}
