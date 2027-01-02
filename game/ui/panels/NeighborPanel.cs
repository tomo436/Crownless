using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Shows a neighbouring village. Prices are available only after the leader has been there, and then as of that visit.</summary>
public partial class NeighborPanel : PanelContainer
{
    private const float NumberWidth = 60;
    private const int RememberRaidDays = 20;

    private readonly Dictionary<Resource, (Label Name, Label Stock, Label Buy, Label Sell)> _wares = [];
    private Label _name = null!, _details = null!, _warning = null!, _prices = null!;
    private TextureRect _portrait = null!;
    private GridContainer _table = null!;
    private Button _ally = null!, _break = null!;
    private int _id;

    /// <summary>The ally whose alliance you are about to break.</summary>
    private int? _askedId;
    private Button _visit = null!, _negotiate = null!, _caravan = null!, _campaign = null!, _tribute = null!, _resettle = null!;

    public event Action? VisitChosen;
    public event Action? CaravanChosen;
    public event Action? CampaignChosen;
    public event Action? NegotiationChosen;
    public event Action? AllianceChosen;

    /// <summary>Confirmed: you go back on your word.</summary>
    public event Action? BreakChosen;
    public event Action? QuestionAsked;
    public event Action? TributeChosen;
    public event Action? ResettlingChosen;

    /// <summary>With the price list the panel reaches almost to the bottom.</summary>
    public bool HasPrices => Visible && _table.Visible;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows, out _portrait);
        _details = Ui.AddLabel(rows);
        _warning = Ui.AddLabel(rows);
        _warning.AddThemeColorOverride("font_color", Ui.DangerColor);
        _prices = Ui.AddLabel(rows);

        _table = new GridContainer { Columns = 4 };
        _table.AddThemeConstantOverride("h_separation", 12);
        _table.AddThemeConstantOverride("v_separation", 1);
        Ui.AddLabel(_table).Text = L.T("Goods");
        foreach (string title in new[] { L.T("Stock"), L.T("Buy"), L.T("Sell") }) AddNumber(_table).Text = title;
        foreach (Resource resource in Merchant.Wares)
        {
            Label name = Ui.AddLabel(_table);
            name.Text = Texts.Name(resource);
            _wares[resource] = (name, AddNumber(_table), AddNumber(_table), AddNumber(_table));
        }
        rows.AddChild(_table);

        var orders = new HBoxContainer();
        rows.AddChild(orders);
        _visit = Ui.AddButton(orders, L.T("Visit"));
        _visit.TooltipText = L.T("Sends the leader there to learn about supplies and prices. They get something to eat there and can warm up at the fire.");
        _visit.Pressed += () => VisitChosen?.Invoke();
        _negotiate = Ui.AddButton(orders, "");
        _negotiate.Pressed += () => NegotiationChosen?.Invoke();
        _ally = Ui.AddButton(orders, "");
        _ally.Pressed += () => AllianceChosen?.Invoke();
        _break = Ui.AddButton(orders, "");
        _break.AddThemeColorOverride("font_color", Ui.DangerColor);
        _break.Pressed += AskOrBreak;
        _caravan = Ui.AddButton(orders, L.T("Caravan"));
        _caravan.Pressed += () => CaravanChosen?.Invoke();
        _campaign = Ui.AddButton(orders, L.T("Campaign"));
        _campaign.TooltipText = L.T("Leads squads with provisions to this village.");
        _campaign.Pressed += () => CampaignChosen?.Invoke();
        _tribute = Ui.AddButton(orders, L.T("Tribute"));
        _tribute.TooltipText = L.T("Opens your realm. There you set what this vassal pays.");
        _tribute.Pressed += () => TributeChosen?.Invoke();
        _resettle = Ui.AddButton(orders, L.T("Resettle"));
        _resettle.TooltipText = L.T("Sends people from your village to live here again. The village becomes your vassal.");
        _resettle.Pressed += () => ResettlingChosen?.Invoke();
        foreach (Button button in new[] { _visit, _negotiate, _ally, _break, _caravan, _campaign, _tribute, _resettle }) button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
    }

    public void ShowNeighbor(GameState game, Neighbor? neighbor)
    {
        Visible = neighbor is not null;
        if (_askedId != neighbor?.Id || neighbor?.Alliance is null) _askedId = null;
        if (neighbor is null) return;

        _id = neighbor.Id;
        _name.Text = neighbor.Name;
        Ui.ShowRuler(_portrait, game.FindKingdom(neighbor.Id)?.Ruler);
        _details.Text = L.F($"{Texts.Describe(neighbor.Biome)}, about {Texts.Days(game.GetTravelDays(neighbor))} away\n");
        _visit.Visible = !neighbor.IsAbandoned;
        bool isTaken = game.Settlers.Any(s => s.RuinId == neighbor.Id);
        _resettle.Visible = neighbor.IsAbandoned && !isTaken;
        _caravan.Visible = !neighbor.IsAbandoned;
        bool isVassal = neighbor.Vassalage is not null;
        _campaign.Visible = !neighbor.IsAbandoned && !isVassal;
        _tribute.Visible = !neighbor.IsAbandoned && isVassal;
        bool isNeeded = neighbor.Alliance is not null && game.Plea?.VillageId == neighbor.Id;
        _campaign.Text = isNeeded ? L.T("Send help") : L.T("Campaign");
        _campaign.TooltipText = isNeeded ? L.T("Leads squads with provisions to your ally. They are fed there and come home when the danger is over.") : L.T("Leads squads with provisions to this village.") + (game.KingdomOf(neighbor) is { } lord ? $"\n{(game.Lord?.KingdomId == lord.CapitalId ? L.T("It belongs to your lord. Attacking it is a revolt.") : L.F($"An attack turns the kingdom of {game.FindNeighbor(lord.CapitalId)!.Name} against you."))}" : "");
        ShowNegotiation(game, neighbor);
        ShowAlliance(game, neighbor);
        _caravan.Disabled = FindFreePost(game) is null;
        _caravan.TooltipText = _caravan.Disabled ? L.T("This requires a finished trading post without a caravan on the road.") : L.T("Sends goods to trade or give away.");
        bool isRestless = neighbor.Vassalage is { Unrest: Unrest.Rebellious };
        _warning.Visible = !neighbor.IsAbandoned && (isRestless || neighbor.IsHungry || neighbor.Battle is not null || neighbor.IsHostile);
        _warning.Text = neighbor.Battle is { IsRevolt: true } ? L.T("Revolt! The village is fighting your squads.")
            : neighbor.Battle is { IsWon: false } ? L.T("There is fighting here!")
            : neighbor.Battle is not null ? L.T("The village has surrendered.")
            : isRestless ? L.F($"Revolt looming: {game.GetRevoltChance(neighbor)}% risk per day")
            : neighbor.IsHungry ? L.T("There is famine here. People are leaving.") : L.T("Only accepts gifts from you now.");
        if (neighbor.IsAbandoned)
        {
            _details.Text += L.T("The village is abandoned.") + (isTaken ? L.T("\nSettlers are on their way here.") : "");
            _prices.Visible = _table.Visible = false;
            ResetSize();
            return;
        }

        int change = neighbor.Residents - neighbor.ResidentsAtNewYear;
        _details.Text += L.F($"Residents: {neighbor.Residents} ({(change == 0 ? L.T("unchanged") : $"{change:+0;-0}")} since the start of the year)\n")
            + L.F($"Mood: {Texts.DescribeMood(neighbor.Mood)}\nRelationship with you: {Texts.DescribeRelation(neighbor.Relation)}\n{DescribeBond(game, neighbor)}\n{DescribeRaid(game, neighbor)}")
            + L.F($"Sells: {Texts.List(neighbor.Wares.Sells)}\nNeeds: {Texts.List(neighbor.Wares.Needs)}");
        _prices.Visible = true;
        _table.Visible = neighbor.LastVisit is not null;
        if (neighbor.LastVisit is { } visit) ShowPrices(game, visit, game.GetStanding(neighbor));
        else _prices.Text = L.T("\nPrices unknown: none of us has been here yet.");
        ResetSize();
    }

    /// <summary>If the leader is in the village, they can negotiate instead of visiting.</summary>
    private void ShowNegotiation(GameState game, Neighbor neighbor)
    {
        NegotiationProblem problem = game.CheckNegotiation(neighbor);
        bool isThere = game.Leader is { } leader && neighbor.Contains(leader.Tile);
        _negotiate.Visible = !neighbor.IsAbandoned && neighbor.Vassalage is null && isThere;
        _visit.Visible &= !_negotiate.Visible;
        _negotiate.Disabled = problem != NegotiationProblem.None;
        Consent consent = game.GetConsent(neighbor);
        _negotiate.Text = L.F($"Negotiate ({consent.Chance}%)");
        _negotiate.TooltipText = (problem == NegotiationProblem.None ? L.T("Asks the village to become your vassal voluntarily.") : Texts.Describe(problem, game.Date.DaysUntil(neighbor.NextTalkTick)))
            + L.F($"\n{Texts.Describe(consent)}\nAfter refusing they do not want to hear about it for {Simulation.GameState.DaysBetweenTalks} days.");
        _details.TooltipText = neighbor.Vassalage is null ? Texts.Describe(consent) : "";
        _details.MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>An alliance is negotiated at the village fire too, but it can be broken from anywhere.</summary>
    private void ShowAlliance(GameState game, Neighbor neighbor)
    {
        _break.Visible = neighbor.Alliance is not null;
        _break.Text = _askedId is null ? L.T("Break alliance") : L.T("Yes, break it!");
        _break.TooltipText = L.F($"Reputation: {Simulation.GameState.BrokenAllianceReputation:F0}. Your ally resents it,\nand the others trust you less.");
        AllianceProblem problem = game.CheckAlliance(neighbor);
        _ally.Visible = !neighbor.IsAbandoned && neighbor is { Vassalage: null, Fealty: null, Alliance: null } && game.Leader is { } leader && neighbor.Contains(leader.Tile);
        _ally.Disabled = problem != AllianceProblem.None;
        AllianceInterest interest = game.GetInterest(neighbor);
        _ally.Text = L.F($"Alliance ({interest.Chance}%)");
        _ally.TooltipText = (problem == AllianceProblem.None ? L.T("Allies help each other in danger. Nobody pays tribute.") : Texts.Describe(problem, game.Date.DaysUntil(neighbor.NextTalkTick)))
            + "\n" + Texts.Describe(interest);
        if (neighbor is { Vassalage: null, Fealty: null, Alliance: null, IsAbandoned: false }) _details.TooltipText += "\n" + Texts.Describe(interest);
    }

    private void AskOrBreak()
    {
        bool isSure = _askedId is not null;
        _askedId = isSure ? null : _id;
        if (isSure) BreakChosen?.Invoke();
        else QuestionAsked?.Invoke();
    }

    /// <summary>To be placed at the end of a line.</summary>
    private static string DescribeAlliance(GameState game, Neighbor neighbor) =>
        game.GetInterest(neighbor).Chance is > 0 and var chance && game.Date.Tick >= neighbor.NextTalkTick ? L.F($", alliance: {chance}%") : "";

    private static string DescribeBond(GameState game, Neighbor neighbor)
    {
        if (neighbor.Alliance is { } alliance && game.FindKingdom(neighbor.Id) is null) return L.F($"Your ally, trust {alliance.Trust:F0} of 100{(alliance.Trust < Alliance.HelpsFrom ? L.T(", sends no help") : "")}");
        if (neighbor.Vassalage is { } bond) return L.F($"Your vassal, loyalty {bond.Loyalty:F0} of 100{(bond.Unrest == Unrest.None ? "" : L.T(", pays nothing"))}");
        int days = game.Date.DaysUntil(neighbor.NextTalkTick), chance = game.GetConsent(neighbor).Chance;
        if (game.KingdomOf(neighbor) is { } kingdom)
        {
            if (kingdom.CapitalId == neighbor.Id) return L.F($"{(game.Lord?.KingdomId == neighbor.Id ? L.T("Capital of your lord") : neighbor.Alliance is { } pact ? L.F($"Capital of your ally, trust {pact.Trust:F0}") : L.T("Capital of a kingdom"))}, fighters: {game.CountFighters(kingdom)}{DescribeAlliance(game, neighbor)}\nRules over: {string.Join(", ", game.VassalsOf(kingdom).Select(v => v.Name))}")
                + "\n" + Texts.Describe(kingdom.Ruler, game.Date, kingdom.IsGreedy)
                + (game.EnemyOf(kingdom) is { } enemy ? L.F($"\nAt war with {game.FindNeighbor(enemy.CapitalId)!.Name}") : "");
            string lord = L.F($"Vassal of {game.FindNeighbor(kingdom.CapitalId)!.Name}");
            return chance == 0 || days > 0 ? lord : L.F($"{lord}, unhappy\n{chance}% chance to switch to you");
        }
        return DescribeSubmission(days, chance) + DescribeAlliance(game, neighbor);
    }

    private static string DescribeSubmission(int days, int chance)
    {
        return days > 0 ? L.F($"Refuses to talk about submission for {Texts.Days(days)}") : chance == 0 ? L.T("Consent to becoming a vassal: no prospect") : L.F($"Consent to becoming a vassal: {chance}% chance");
    }

    private static string DescribeRaid(GameState game, Neighbor neighbor)
    {
        if (neighbor.LastRaidTick is not { } tick) return "";
        long days = (game.Date.Tick - tick) / Simulation.Time.GameDate.TicksPerDay;
        return days > RememberRaidDays ? "" : L.F($"Bandits raided it {Texts.DaysAgo(days)}.\n");
    }

    /// <summary>A finished trading post without a caravan on the road.</summary>
    public static Structure? FindFreePost(GameState game) =>
        game.Map.Structures.FirstOrDefault(s => s is { Kind: StructureKind.TradingPost, IsBuilt: true } && game.FindCaravan(s.Id) is null);

    private void ShowPrices(GameState game, Visit visit, float standing)
    {
        int days = (int)((game.Date.Tick - visit.Tick) / Simulation.Time.GameDate.TicksPerDay);
        // Without a blank line before it, otherwise the panel no longer fits the screen after hunger and a raid.
        _prices.Text = L.F($"Prices in gold as of {(days == 0 ? L.T("today") : L.F($"{(days == 1 ? L.T("1 day") : L.F($"{days} days", "dative"))} ago"))}");
        foreach ((Resource resource, (Label name, Label stock, Label buy, Label sell)) in _wares)
        {
            Deal purchase = Neighbor.GetPurchase(visit, resource, standing), sale = Neighbor.GetSale(visit, resource, standing);
            name.Text = $"{sale.Amount} {Texts.Name(resource)}";
            stock.Text = visit.Stock[resource].ToString();
            buy.Text = purchase.Amount < sale.Amount ? "-" : purchase.Price.ToString();
            sell.Text = sale.Price == 0 ? "-" : sale.Price.ToString();
        }
    }

    private static Label AddNumber(Container parent)
    {
        Label label = Ui.AddLabel(parent);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.CustomMinimumSize = new Vector2(NumberWidth, 0);
        return label;
    }
}
