using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Equips a caravan: destination, carriers, escort, cargo, purchases and gold. Remembers the last order for the next journey.</summary>
public partial class CaravanPanel : PanelContainer
{
    /// <summary>Far enough right of the centre that the supplies and the build menu on the left stay visible.</summary>
    private const float OffsetFromCenter = 194;

    private const int GoldStep = 10;
    private const int Halves = 2;
    private const float NameWidth = 88, NumberWidth = 34, StepWidth = 28;

    private readonly Dictionary<Resource, int> _load = [], _purchases = [];
    private readonly Dictionary<Resource, (Label Stock, Stepper Load, Stepper Buy)> _wares = [];
    private readonly Button[] _carriers = new Button[Caravan.MaxCarriers];
    private Label _target = null!, _details = null!, _weight = null!, _estimate = null!, _problem = null!, _escort = null!, _danger = null!;
    private Stepper _gold = null!;
    private Button _gift = null!, _send = null!;
    private GameState? _game;
    private Structure? _post;
    private int _neighborId, _escortId, _carrierCount = 1, _goldAmount;
    private bool _isGift;

    /// <summary>A number between minus and plus.</summary>
    private sealed record Stepper(Button Less, Label Amount, Button More);

    public event Action<CaravanPlan>? SendChosen;
    public event Action? CloseChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        var header = new HBoxContainer();
        rows.AddChild(header);
        Ui.AddTitle(header, L.T("Equip caravan")).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Ui.AddButton(header, L.T("Close")).Pressed += () => CloseChosen?.Invoke();

        var target = new HBoxContainer();
        rows.AddChild(target);
        Ui.AddLabel(target).Text = L.T("Destination");
        Ui.AddButton(target, "<").Pressed += () => ChangeTarget(-1);
        _target = Ui.AddLabel(target);
        _target.CustomMinimumSize = new Vector2(150, 0);
        _target.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.AddButton(target, ">").Pressed += () => ChangeTarget(1);
        Ui.AddLabel(target).Text = L.T("     Carriers");
        var group = new ButtonGroup();
        for (int i = 0; i < _carriers.Length; i++)
        {
            int count = i + 1;
            _carriers[i] = Ui.AddToggle(target, count.ToString(), group);
            _carriers[i].TooltipText = L.F($"Each leads a donkey with {Caravan.LoadPerCarrier} goods and is missing at work until they return.");
            _carriers[i].Pressed += () => Change(() => _carrierCount = count);
        }
        _weight = Ui.AddLabel(target);
        var escort = new HBoxContainer();
        rows.AddChild(escort);
        Ui.AddLabel(escort).Text = L.T("Escort");
        Ui.AddButton(escort, "<").Pressed += () => ChangeEscort(-1);
        _escort = Ui.AddLabel(escort);
        _escort.CustomMinimumSize = new Vector2(150, 0);
        _escort.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.AddButton(escort, ">").Pressed += () => ChangeEscort(1);
        _danger = Ui.AddLabel(escort);
        _danger.MouseFilter = MouseFilterEnum.Stop;
        _danger.TooltipText = L.T("Valuable cargo and a bandit camp in the area make the journey more dangerous.\nA squad deters and fights, but needs provisions and is missing in the village until it returns.");
        _details = Ui.AddLabel(rows);

        var halves = new HBoxContainer();
        halves.AddThemeConstantOverride("separation", 28);
        rows.AddChild(halves);
        int perHalf = (Merchant.Wares.Count + Halves - 1) / Halves;
        foreach (Resource[] wares in Merchant.Wares.Chunk(perHalf)) halves.AddChild(CreateTable(wares));

        var money = new HBoxContainer();
        rows.AddChild(money);
        Ui.AddLabel(money).Text = L.T("Gold to take along");
        _gold = AddStepper(money, step => Change(() => _goldAmount = Math.Clamp(_goldAmount + step * GoldStep, 0, _game!.Stock[Resource.Gold])));
        _gift = Ui.AddToggle(money, L.T("Give cargo away"));
        _gift.TooltipText = L.T("Brings no gold, but does a lot for the relationship. Food helps most when the village is starving.");
        _gift.Pressed += () => Change(() => _isGift = !_isGift);

        _estimate = Ui.AddLabel(rows);
        _problem = Ui.AddLabel(rows);
        _problem.AddThemeColorOverride("font_color", Ui.DangerColor);
        _send = Ui.AddButton(rows, L.T("Send out"));
        _send.Pressed += () => SendChosen?.Invoke(CreatePlan());

        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Color.FromHtml("211c1a") });
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        OffsetLeft += OffsetFromCenter;
        OffsetRight += OffsetFromCenter;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>Chooses the destination without changing the rest of the order.</summary>
    public void SetTarget(int neighborId) => _neighborId = neighborId;

    /// <param name="post">The trading post it departs from, or null if the panel is closed.</param>
    public void ShowState(GameState game, Structure? post)
    {
        _game = game;
        _post = post;
        Visible = post is not null;
        if (post is null) return;

        List<Neighbor> targets = GetTargets();
        if (targets.Count > 0 && targets.All(n => n.Id != _neighborId)) _neighborId = targets[0].Id;
        Neighbor? neighbor = game.FindNeighbor(_neighborId);
        if (GetEscorts().All(s => s.Id != _escortId)) _escortId = 0;
        CaravanPlan plan = CreatePlan();
        int capacity = _carrierCount * Caravan.LoadPerCarrier;

        _target.Text = neighbor?.Name ?? L.T("none", "neuter");
        _details.Text = neighbor is null ? "" : Describe(neighbor, plan);
        _escort.Text = GetEscorts().Find(s => s.Id == _escortId) is { } squad ? $"{Texts.Name(squad)} ({game.GetMembers(squad).Count()})" : L.T("none", "masculine");
        (int percent, int bandits) = game.GetDanger(plan);
        _danger.Text = "  " + Texts.DescribeDanger(percent, bandits);
        for (int i = 0; i < _carriers.Length; i++) _carriers[i].SetPressedNoSignal(i + 1 == _carrierCount);
        _weight.Text = L.F($"  Cargo {Sum(_load)} of {capacity}, purchases {Sum(_purchases)} of {capacity}");
        foreach ((Resource resource, (Label stock, Stepper load, Stepper buy)) in _wares)
        {
            stock.Text = game.Stock[resource].ToString();
            ShowStepper(load, _load.GetValueOrDefault(resource), canAdd: GetRoom(_load) > 0 && _load.GetValueOrDefault(resource) < game.Stock[resource]);
            ShowStepper(buy, _purchases.GetValueOrDefault(resource), canAdd: GetRoom(_purchases) > 0);
            if (neighbor is not null) ShowPrices(neighbor, resource, load, buy);
        }
        ShowStepper(_gold, _goldAmount, canAdd: _goldAmount < game.Stock[Resource.Gold]);
        _gift.SetPressedNoSignal(_isGift);
        _estimate.Text = DescribeEstimate(plan);
        CaravanProblem problem = game.CheckCaravan(post, plan);
        _problem.Text = Texts.Describe(problem);
        _send.Disabled = problem != CaravanProblem.None;
        ResetSize();
    }

    private Container CreateTable(Resource[] wares)
    {
        var table = new GridContainer { Columns = 4 };
        table.AddThemeConstantOverride("h_separation", 12);
        foreach (string title in new[] { L.T("Goods"), L.T("Storage"), L.T("Take along"), L.T("Buy there") })
        {
            Label label = Ui.AddLabel(table);
            label.Text = title;
            if (label.GetIndex() > 0) label.HorizontalAlignment = HorizontalAlignment.Center;
        }
        foreach (Resource resource in wares)
        {
            Label name = Ui.AddLabel(table), stock = Ui.AddLabel(table);
            name.Text = Texts.Name(resource);
            name.CustomMinimumSize = new Vector2(NameWidth, 0);
            stock.HorizontalAlignment = HorizontalAlignment.Right;
            int lot = Prices.GetLot(resource);
            Stepper load = AddStepper(table, step => Change(() => Step(_load, resource, step * lot, _game!.Stock[resource])));
            Stepper buy = AddStepper(table, step => Change(() => Step(_purchases, resource, step * lot, int.MaxValue)));
            _wares[resource] = (stock, load, buy);
        }
        return table;
    }

    private static Stepper AddStepper(Container parent, Action<int> step)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        Button less = Ui.AddButton(row, "-");
        Label amount = Ui.AddLabel(row);
        Button more = Ui.AddButton(row, "+");
        amount.HorizontalAlignment = HorizontalAlignment.Center;
        amount.CustomMinimumSize = new Vector2(NumberWidth, 0);
        less.CustomMinimumSize = more.CustomMinimumSize = new Vector2(StepWidth, 0);
        less.Pressed += () => step(-1);
        more.Pressed += () => step(1);
        return new Stepper(less, amount, more);
    }

    private static void ShowStepper(Stepper stepper, int amount, bool canAdd)
    {
        stepper.Amount.Text = amount.ToString();
        stepper.Less.Disabled = amount == 0;
        stepper.More.Disabled = !canAdd;
    }

    private void ShowPrices(Neighbor neighbor, Resource resource, Stepper load, Stepper buy)
    {
        if (neighbor.LastVisit is not { } visit)
        {
            load.More.TooltipText = buy.More.TooltipText = L.T("Price unknown");
            return;
        }
        float standing = _game!.GetStanding(neighbor);
        Deal sale = Neighbor.GetSale(visit, resource, standing), purchase = Neighbor.GetPurchase(visit, resource, standing);
        load.More.TooltipText = L.F($"There, last time: {sale.Amount} for {sale.Price} gold");
        buy.More.TooltipText = purchase.Amount == 0 ? L.T("They had none of this last time.") : L.F($"There, last time: {purchase.Amount} for {purchase.Price} gold");
    }

    private void Change(Action change)
    {
        change();
        if (_game is not null) ShowState(_game, _post);
    }

    private void Step(Dictionary<Resource, int> amounts, Resource resource, int change, int most)
    {
        int now = amounts.GetValueOrDefault(resource);
        most = Math.Max(0, Math.Min(most, now + GetRoom(amounts)));
        amounts[resource] = Math.Clamp(now + change, 0, most);
    }

    private int GetRoom(Dictionary<Resource, int> amounts) => _carrierCount * Caravan.LoadPerCarrier - Sum(amounts);

    private static int Sum(Dictionary<Resource, int> amounts) => amounts.Values.Sum();

    private void ChangeTarget(int step)
    {
        List<Neighbor> targets = GetTargets();
        if (targets.Count == 0) return;
        int index = targets.FindIndex(n => n.Id == _neighborId);
        Change(() => _neighborId = targets[(index + step + targets.Count) % targets.Count].Id);
    }

    private void ChangeEscort(int step)
    {
        List<int> choices = [0, .. GetEscorts().Select(s => s.Id)];
        Change(() => _escortId = choices[(choices.IndexOf(_escortId) + step + choices.Count) % choices.Count]);
    }

    /// <summary>Squads that can come along right now.</summary>
    private List<Squad> GetEscorts() => _game!.Squads.Where(s => s is { IsRouted: false, IsAway: false } && !_game.IsLordGuard(s)).OrderBy(s => s.Id).ToList();

    /// <summary>Inhabited villages, the nearest first.</summary>
    private List<Neighbor> GetTargets() =>
        _game!.Neighbors.Where(n => !n.IsAbandoned).OrderBy(_game.GetTravelDays).ThenBy(n => n.Id).ToList();

    private CaravanPlan CreatePlan() => new(_neighborId, _carrierCount, ToGoods(_load), ToGoods(_purchases), _goldAmount, _isGift, _escortId);

    private static List<Goods> ToGoods(Dictionary<Resource, int> amounts) =>
        amounts.Where(a => a.Value > 0).OrderBy(a => a.Key).Select(a => new Goods(a.Key, a.Value)).ToList();

    private string Describe(Neighbor neighbor, CaravanPlan plan) =>
        L.F($"{Texts.Describe(neighbor.Biome)}, {Texts.Days(_game!.GetTravelDays(neighbor))} of travel. Relationship: {Texts.DescribeRelation(neighbor.Relation)}. ")
        + L.F($"Provisions: {_game.CountProvisions(neighbor, _game.CountPeople(plan))} meals\n")
        + L.F($"Sells: {Texts.List(neighbor.Wares.Sells)}. Needs: {Texts.List(neighbor.Wares.Needs)}");

    private string DescribeEstimate(CaravanPlan plan)
    {
        if (_game!.EstimateCaravan(plan) is not { } result) return L.T("Prices unknown: none of us has been here yet.\n");
        string sold = plan.IsGift ? L.F($"Gives away: {Texts.ListInLine(plan.Load)}") : L.F($"Sells about {Texts.ListInLine(result.Sold)} for {result.Earned} gold");
        string bought = result.Bought.Count == 0 ? L.T("Buys nothing") : L.F($"Buys about {Texts.ListInLine(result.Bought)} for {result.Spent} gold");
        return $"{sold}\n{bought}";
    }
}
