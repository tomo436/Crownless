using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows name, activity and needs of the selected resident.</summary>
public partial class ResidentPanel : PanelContainer
{
    private Label _name = null!, _details = null!, _job = null!, _promise = null!, _activity = null!;
    private Label _family = null!;
    private Button _successor = null!, _marry = null!;
    private readonly ProgressBar _satiety = new(), _warmth = new(), _health = new(), _contentment = new();

    public event Action? SuccessorChosen;
    public event Action? MarriageChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);
        _family = Ui.AddLabel(rows);
        _job = Ui.AddLabel(rows);
        _promise = Ui.AddLabel(rows);
        _activity = Ui.AddLabel(rows);

        var needs = new GridContainer { Columns = 2 };
        AddNeed(needs, L.T("Satiety"), _satiety, "d9a441");
        AddNeed(needs, L.T("Warmth"), _warmth, "d9603b");
        AddNeed(needs, L.T("Health"), _health, "5fae4b");
        AddNeed(needs, L.T("Contentment"), _contentment, "5a93c9");
        rows.AddChild(needs);
        _marry = Ui.AddButton(rows, "");
        _marry.Pressed += () => MarriageChosen?.Invoke();
        _successor = Ui.AddButton(rows, "");
        _successor.Pressed += () => SuccessorChosen?.Invoke();
        Visible = false;
    }

    public void ShowResident(GameState game, Resident? resident)
    {
        Visible = resident is not null;
        if (resident is null) return;

        _name.Text = resident.IsLeader ? $"{resident.Name} ({(resident.IsFemale ? L.T("Leader", "female") : L.T("Leader"))})"
            : resident == game.Successor ? $"{resident.Name} ({(resident.IsFemale ? L.T("Successor", "female") : L.T("Successor"))})" : resident.Name;
        _family.Text = Texts.DescribeFamily(game, resident);
        _family.Visible = _family.Text.Length > 0;
        MarriageProblem problem = game.CheckMarriage(resident);
        _marry.Visible = !resident.IsLeader && problem is not (MarriageProblem.NoLeader or MarriageProblem.TooYoung or MarriageProblem.Married or MarriageProblem.Related) && !resident.IsLevy;
        _marry.Disabled = problem != MarriageProblem.None;
        _marry.Text = L.T("Marry your leader");
        _marry.TooltipText = problem == MarriageProblem.None ? L.F($"The village celebrates with {GameState.FeastMeals} meals from storage.\n")
            + (resident.IsFemale == game.Leader!.IsFemale ? L.T("Without children, your leader's partner inherits the leadership.") : L.T("Their children inherit the leadership.")) : Texts.Describe(problem);
        _successor.Visible = !resident.IsLeader && !resident.IsLevy && !resident.IsChild && resident != game.Successor;
        _successor.Text = resident.IsFemale ? L.T("Appoint as successor", "female") : L.T("Appoint as successor");
        _details.Text = L.F($"Aged {resident.AgeAt(game.Date)}, {string.Join(", ", resident.Traits.Select(Texts.Name))}");
        Structure? employer = resident.EmployerId is { } id ? game.Map.FindStructure(id) : null;
        _job.Text = resident.IsSick ? L.F($"Is ill, recovers in about {Texts.InDays(Math.Max(1, (resident.SickTicks + GameDate.TicksPerDay / 2) / GameDate.TicksPerDay))}")
            : resident.IsChild ? L.F($"Plays until the age of {Resident.AdultAge}")
            : resident.IsWounded ? L.T("Wounded, cannot work") + (resident.CampaignId == 0 ? "" : L.T("\nIs on a campaign"))
            : resident.IsEscort ? L.T("Protects a caravan")
            : resident.CaravanId != 0 ? L.T("Belongs to a caravan")
            : resident.CampaignId != 0 ? L.T("Is on a campaign")
            : resident.Soldier != Simulation.Combat.SoldierKind.None ? Texts.DescribeSoldier(resident)
            : game.FindNeighbor(resident.LevyOf) is { } home ? L.F($"Serves you on behalf of {home.Name}")
            : L.T("Workplace: ") + (employer is null ? L.T("none", "masculine") : Texts.Name(employer.Kind))
            + (resident.ToolUses > 0 ? L.T("\nHas tools, works faster") : "");
        if (resident.ClothesTicks > 0) _job.Text += L.T("\nHas warm clothing");
        Promise? promise = game.Promises.FirstOrDefault(p => p.ResidentId == resident.Id);
        _promise.Text = resident.IsLeader ? DescribeSkills(resident)
            : promise is not null ? L.F($"Promised: {Texts.Name(promise.Wish)}")
            // Whoever might lead one day is judged by the same skills.
            : resident.IsOfRulingFamily || resident == game.Successor || _marry.Visible ? DescribeSkills(resident) : "";
        _promise.Visible = _promise.Text.Length > 0;
        _activity.Text = Texts.DescribeActivity(resident)
            + (resident.Carrying is { } goods ? L.F($" (carrying {goods.Amount} {Texts.Name(goods.Resource)})") : "");
        _satiety.Value = resident.Satiety;
        _warmth.Value = resident.Warmth;
        _health.Value = resident.Health;
        _contentment.Value = resident.Contentment;
        ResetSize();
    }

    private static string DescribeSkills(Resident person) =>
        L.F($"Charisma: {person.Charisma} of 10\nLeadership: {person.Leadership} of 10\nAdministration: {person.Administration} of 10");

    private static void AddNeed(Container parent, string title, ProgressBar bar, string color)
    {
        parent.AddChild(new Label { Text = title });
        bar.MaxValue = Resident.MaxNeed;
        bar.CustomMinimumSize = new Vector2(150, 0);
        bar.SizeFlagsVertical = SizeFlags.Fill;
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Color.FromHtml(color) });
        parent.AddChild(bar);
    }
}
