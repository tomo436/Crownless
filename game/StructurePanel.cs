using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Shows the selected building with workers, priority and demolition.</summary>
public partial class StructurePanel : PanelContainer
{
    private Label _name = null!, _description = null!, _state = null!;
    private Button _demolish = null!, _pay = null!, _equip = null!, _cancelCaravan = null!;
    private readonly VBoxContainer _productRows = new(), _priorityRows = new(), _soldierRows = new(), _soldiers = new();
    private readonly Dictionary<SoldierKind, Button> _recruit = [];
    private readonly Dictionary<int, (HBoxContainer Row, Label Name)> _soldierLines = [];
    private readonly Dictionary<Resource, Button> _products = [];
    private readonly Dictionary<WorkPriority, Button> _priorities = [];

    public event Action<WorkPriority>? PriorityChosen;
    public event Action<Resource>? ProductChosen;
    public event Action? DemolishChosen;
    public event Action<SoldierKind>? RecruitChosen;
    public event Action<int>? DischargeChosen;
    public event Action? PayToggled;
    public event Action? EquipChosen;
    public event Action? CancelCaravanChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _description = Ui.AddLabel(rows);
        _state = Ui.AddLabel(rows);

        Ui.AddLabel(_productRows).Text = L.T("Produce");
        var products = new HBoxContainer();
        var productGroup = new ButtonGroup();
        foreach (Resource product in Recipe.ProductsOf(StructureKind.Smithy))
        {
            Button button = Ui.AddToggle(products, Texts.Name(product), productGroup);
            button.Pressed += () => ProductChosen?.Invoke(product);
            _products[product] = button;
        }
        _productRows.AddChild(products);
        rows.AddChild(_productRows);

        Ui.AddLabel(_priorityRows).Text = L.T("Priority");
        var buttons = new HBoxContainer();
        var group = new ButtonGroup();
        foreach (WorkPriority priority in Enum.GetValues<WorkPriority>())
        {
            Button button = Ui.AddToggle(buttons, Texts.Name(priority), group);
            button.Pressed += () => PriorityChosen?.Invoke(priority);
            _priorities[priority] = button;
        }
        _priorityRows.AddChild(buttons);
        rows.AddChild(_priorityRows);

        _soldierRows.AddChild(_soldiers);
        Ui.AddLabel(_soldierRows).Text = L.T("Train");
        var kinds = new HBoxContainer();
        foreach ((SoldierKind kind, string text) in new[] { (SoldierKind.Swordsman, L.T("Swordsman")), (SoldierKind.Archer, L.T("Archer")) })
        {
            Button button = Ui.AddButton(kinds, text);
            button.Pressed += () => RecruitChosen?.Invoke(kind);
            _recruit[kind] = button;
        }
        _soldierRows.AddChild(kinds);
        _pay = Ui.AddToggle(_soldierRows, "");
        _pay.TooltipText = L.T("Every soldier gets 1 gold each morning, then eats normally and fights more bravely.\nWithout pay they eat twice as much.");
        _pay.Pressed += () => PayToggled?.Invoke();
        rows.AddChild(_soldierRows);

        _equip = Ui.AddButton(rows, L.T("Equip caravan"));
        _equip.Pressed += () => EquipChosen?.Invoke();
        _cancelCaravan = Ui.AddButton(rows, L.T("Cancel caravan"));
        _cancelCaravan.TooltipText = L.T("All goods return to storage.");
        _cancelCaravan.Pressed += () => CancelCaravanChosen?.Invoke();
        _demolish = Ui.AddButton(rows, "");
        _demolish.Pressed += () => DemolishChosen?.Invoke();
        Visible = false;
    }

    public void ShowStructure(GameState game, Structure? structure)
    {
        Visible = structure is not null;
        if (structure is null) return;

        _name.Text = Texts.Name(game, structure.Kind);
        _description.Text = Texts.Description(structure.Kind);
        _state.Text = DescribeState(game, structure);
        _state.Visible = _state.Text.Length > 0;
        _priorityRows.Visible = structure.Info.WorkSlots > 0;
        foreach ((WorkPriority key, Button button) in _priorities) button.SetPressedNoSignal(key == structure.Priority);
        _productRows.Visible = structure.Product is not null;
        foreach ((Resource key, Button button) in _products) button.SetPressedNoSignal(key == structure.Product);
        _soldierRows.Visible = structure is { IsBuilt: true, Info.SoldierPlaces: > 0 };
        if (_soldierRows.Visible) ShowSoldiers(game, structure);
        Caravan? caravan = game.FindCaravan(structure.Id);
        _equip.Visible = structure is { IsBuilt: true, Kind: StructureKind.TradingPost } && caravan is null;
        _cancelCaravan.Visible = caravan?.State == CaravanState.Gathering;
        _demolish.Visible = game.CanDemolish(structure);
        (int wood, int stone) = game.GetRefund(structure);
        _demolish.Text = L.F($"Demolish (+{Texts.Materials(wood, stone)})");
        ResetSize();
    }

    /// <summary>One line per soldier, so that each can be discharged individually.</summary>
    private void ShowSoldiers(GameState game, Structure barracks)
    {
        List<Resident> soldiers = game.GetSoldiers(barracks).ToList();
        foreach (int id in _soldierLines.Keys.Except(soldiers.Select(s => s.Id)).ToList())
        {
            _soldiers.RemoveChild(_soldierLines[id].Row);
            _soldierLines[id].Row.QueueFree();
            _soldierLines.Remove(id);
        }
        foreach (Resident soldier in soldiers)
        {
            if (!_soldierLines.TryGetValue(soldier.Id, out (HBoxContainer Row, Label Name) line))
            {
                int id = soldier.Id;
                line.Row = new HBoxContainer();
                line.Name = Ui.AddLabel(line.Row);
                line.Name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                Ui.AddButton(line.Row, L.T("Discharge")).Pressed += () => DischargeChosen?.Invoke(id);
                _soldiers.AddChild(line.Row);
                _soldierLines[id] = line;
            }
            bool isAway = soldier.CaravanId != 0 || soldier.CampaignId != 0;
            line.Name.Text = $"{soldier.Name}\n{Texts.DescribeSoldier(soldier)}{(isAway ? L.T(", away") : "")}";
            line.Row.GetChild<Button>(1).Disabled = isAway;
        }
        _pay.SetPressedNoSignal(game.PaysSoldiers);
        _pay.Text = game.PaysSoldiers ? L.F($"Pay: {game.Residents.Count(r => r.Soldier != SoldierKind.None)} gold per day") : L.T("Pay: not being paid");
        foreach ((SoldierKind kind, Button button) in _recruit) button.Disabled = game.GetRecruitProblem(barracks, kind) != RecruitProblem.None;
    }

    /// <summary>For the most urgent need one reason is enough, without weapons both are listed.</summary>
    private static string DescribeBarracks(GameState game, Structure barracks)
    {
        IEnumerable<string> problems = new[] { SoldierKind.Swordsman, SoldierKind.Archer }
            .Select(kind => Texts.Describe(game.GetRecruitProblem(barracks, kind), kind)).Where(t => t.Length > 0).Distinct();
        return string.Join("\n", problems.Prepend(L.F($"Soldiers: {game.GetSoldiers(barracks).Count()} of {barracks.Info.SoldierPlaces}")));
    }

    private static string ListMembers(GameState game, Caravan caravan, bool isEscort) =>
        string.Join(",\n", game.GetMembers(caravan).Where(m => m.IsEscort == isEscort).Select(m => m.Name).Chunk(3).Select(names => string.Join(", ", names)));

    private static string DescribeCaravan(GameState game, Caravan? caravan) => caravan is null ? L.T("No caravan on the road.")
        : L.F($"Caravan to {game.FindNeighbor(caravan.Plan.NeighborId)?.Name}:\n{Texts.Describe(caravan)}\n")
            + L.F($"Carriers: {ListMembers(game, caravan, isEscort: false)}\n")
            + (caravan.Plan.EscortId == 0 ? "" : L.F($"Escort: {ListMembers(game, caravan, isEscort: true)}\n"))
            + L.F($"On board: {Texts.List(caravan.Cargo.Contents)}");

    private static string DescribeState(GameState game, Structure structure)
    {
        if (structure.IsBurning) return L.F($"On fire! {structure.Damage:P0} destroyed");
        if (!structure.IsBuilt) return L.F($"Construction site: {structure.BuildProgress:P0} done");
        if (structure.Kind == StructureKind.Campfire && !Climate.NeedsWinterFire(game.Climate)) return L.T("No coal is needed in this warm land.");
        if (structure.Kind == StructureKind.Campfire) return game.FireBurns ? L.T("The fire is burning.") : L.T("The fire is out. There is no coal!");
        if (structure.Info.SoldierPlaces > 0) return DescribeBarracks(game, structure);
        if (structure.Kind == StructureKind.TradingPost) return DescribeCaravan(game, game.FindCaravan(structure.Id));
        if (structure.Kind == StructureKind.Chapel) return L.F($"Residents with a seat: {game.Solace:P0}");
        if (structure.Info.WorkSlots == 0) return "";

        List<string> workers = game.Residents.Where(r => r.EmployerId == structure.Id).Select(r => r.Name).ToList();
        string text = L.F($"Workers: {workers.Count} of {structure.Info.WorkSlots}");
        if (workers.Count > 0) text += $"\n{string.Join(", ", workers)}";
        if (structure.Kind == StructureKind.Woodcutter) text += "\n" + Texts.DescribeForest(game.CountTrees(structure));
        if (structure.Kind == StructureKind.Healer) text += L.F($"\nPatients: {game.Residents.Count(r => !r.IsFit)}");
        if (structure.Kind == StructureKind.HunterLodge) text += "\n" + Texts.DescribeWildlife(game.GetWildlife(structure));
        if (structure.Product is not null && Recipe.For(structure) is { } recipe)
        {
            text += $"\n{Texts.Describe(recipe)}";
            SmithyProblem problem = game.GetSmithyProblem(structure);
            if (problem != SmithyProblem.None) text += $"\n{Texts.Describe(problem)}";
        }
        if (structure.FieldTiles.Count == 0) return text;

        int Count(FieldState state) => Enumerable.Range(0, structure.FieldTiles.Count).Count(i => structure.GetField(i) == state);
        return text + L.F($"\nHarvest per field: {game.GetGrainPerField(structure)} grain") + (game.IsWatered(structure) ? L.T("\nA well waters the fields.") : "") + L.F($"\nFields: {Count(FieldState.Fallow)} empty, {Count(FieldState.Sown)} sown, {Count(FieldState.Ripe)} ripe");
    }
}
