using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Everyone who lives in the village, where they can work, and what was promised to them.</summary>
public partial class VillageTab : PanelContainer
{
    private const int MaxPromises = 4;
    private const int LinesPerPage = 9;

    private static readonly Color Good = Color.FromHtml("7fd05f"), Some = Color.FromHtml("f2c53d");

    private readonly Pages _people = new(LinesPerPage, Icons.Get(Symbol.Heart));
    private readonly Pages _work = new(LinesPerPage, Icons.Get(Symbol.Build)) { Visible = false };
    private GameState? _game;
    private Label _summary = null!, _promises = null!;

    public event Action<int>? ResidentChosen;
    public event Action<StructureKind>? WorkplaceChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        Ui.AddTitle(rows, L.T("Your village"));
        var views = new HBoxContainer();
        rows.AddChild(views);
        var group = new ButtonGroup();
        Button people = Ui.AddToggle(views, L.T("People"), group), work = Ui.AddToggle(views, L.T("Workplaces"), group);
        people.SetPressedNoSignal(true);
        people.Pressed += () => Show(isWork: false);
        work.Pressed += () => Show(isWork: true);
        _summary = Ui.AddLabel(rows);
        _summary.CustomMinimumSize = new Vector2(Ui.TabWidth, 0);
        rows.AddChild(_people);
        _people.Chosen += id => ResidentChosen?.Invoke(id);
        rows.AddChild(_work);
        _work.Chosen += kind => WorkplaceChosen?.Invoke((StructureKind)kind);
        _promises = Ui.AddLabel(rows);
    }

    public void ShowState(GameState game)
    {
        _game = game;
        if (!Visible) return;
        _promises.Visible = !_work.Visible && game.Promises.Count > 0;
        if (_work.Visible) ShowWork(game);
        else ShowPeople(game);
        ResetSize();
    }

    private void Show(bool isWork)
    {
        (_people.Visible, _work.Visible) = (!isWork, isWork);
        // While paused, nobody else refreshes the list.
        if (_game is not null) ShowState(_game);
    }

    private void ShowWork(GameState game)
    {
        IReadOnlyList<Workplaces> all = Workplaces.List(game);
        _summary.Text = L.F($"Workplaces: {all.Sum(w => w.Slots)}   Filled: {all.Sum(w => w.Taken)}   Free: {all.Sum(w => w.Free)}\n")
            + L.F($"Nothing to do: {all.Sum(w => w.Idle)}   Closed: {all.Sum(w => w.Closed)}   People without work: {CountFree(game)}");
        List<Structure> barracks = game.Map.Structures.Where(s => s.IsBuilt && s.Info.SoldierPlaces > 0).ToList();
        IEnumerable<Pages.Line> lines = all.Select(w => new Pages.Line((int)w.Kind, NameKind(w.Kind, w.Buildings), Describe(w), w.Free > 0 ? Some : w.Taken > 0 ? Good : Style.Faint));
        if (barracks.Count > 0)
        {
            int soldiers = barracks.Sum(b => game.GetSoldiers(b).Count()), places = barracks.Sum(b => b.Info.SoldierPlaces);
            lines = lines.Append(new Pages.Line((int)StructureKind.Barracks, NameKind(StructureKind.Barracks, barracks.Count), L.F($"{soldiers} of {places} soldiers"), soldiers < places ? Some : Good));
        }
        _work.ShowLines(lines);
    }

    private static string NameKind(StructureKind kind, int count) => count > 1 ? $"{Texts.Name(kind)} ({count})" : Texts.Name(kind);

    private static string Describe(Workplaces work)
    {
        string filled = L.F($"{work.Taken} of {work.Slots}");
        if (work.Idle > 0) filled = L.T("nothing to do") + ", " + filled;
        return work.Closed > 0 ? L.T("closed", "workplace") + ", " + filled : filled;
    }

    private void ShowPeople(GameState game)
    {
        _summary.Text = L.F($"Residents: {game.Villagers}   Housing: {game.Housing}   Children: {game.Residents.Count(r => r.IsChild)}\n")
            + L.F($"Without work: {CountFree(game)}   Ill: {game.Residents.Count(r => r.IsSick)}   World: {game.Map.Seed}");
        _people.ShowLines(game.Residents.OrderBy(r => Rank(game, r)).ThenBy(r => r.Name).Select(r =>
            new Pages.Line(r.Id, Texts.NameWithRank(game, r), Texts.DescribeWork(game, r), GetMood(r.Contentment))));
        _promises.Text = DescribePromises(game);
    }

    /// <summary>The heart of a happy person is green, that of an unhappy one red.</summary>
    private static Color GetMood(float contentment) => contentment >= 60 ? Good : contentment >= 35 ? Some : Color.FromHtml("e2504a");

    private static int CountFree(GameState game) => game.Residents.Count(r => !r.IsChild && IsFree(r));

    private static bool IsFree(Resident person) => person is { IsLeader: false, EmployerId: null, IsSick: false, IsWounded: false, CaravanId: 0, CampaignId: 0, SquadId: 0 };

    /// <summary>Whoever needs attention comes first.</summary>
    private static int Rank(GameState game, Resident person) => person.IsLeader ? 0 : person == game.Successor ? 1 : person.IsSick || person.IsWounded ? 2 : person.IsChild ? 5 : IsFree(person) ? 3 : 4;

    private static string DescribePromises(GameState game)
    {
        IEnumerable<string> lines = game.Promises.OrderBy(p => p.DueTick).Take(MaxPromises).Select(p =>
            L.F($"{game.Residents.FirstOrDefault(r => r.Id == p.ResidentId)?.Name}: {Texts.Name(p.Wish)}, {Texts.Days(game.Date.DaysUntil(p.DueTick))} left"));
        int more = game.Promises.Count - MaxPromises;
        return L.T("Open promises\n") + string.Join("\n", lines) + (more > 0 ? L.F($"\nand {more} more") : "");
    }
}
