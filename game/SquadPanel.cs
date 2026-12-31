using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Godot;

namespace Crownless;

/// <summary>Shows the selected squad and takes orders for it.</summary>
public partial class SquadPanel : PanelContainer
{
    private Label _hint = null!, _name = null!, _state = null!, _members = null!, _campaign = null!;
    private readonly ProgressBar _morale = new();
    private Button _hold = null!, _retreat = null!, _dismiss = null!, _endCampaign = null!, _attack = null!;

    /// <summary>Campaign for which "Attack village" has already been clicked once. Only the second click counts.</summary>
    private int? _askedId;
    private int? _campaignId;
    private bool _isWon;

    public event Action? HoldChosen;
    public event Action? RetreatChosen;
    public event Action? DismissChosen;
    public event Action? EndCampaignChosen;
    public event Action? AttackChosen;
    public event Action? SettleChosen;
    public event Action? QuestionAsked;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _state = Ui.AddLabel(rows);
        _campaign = Ui.AddLabel(rows);
        _attack = Ui.AddButton(rows, "");
        _attack.AddThemeColorOverride("font_color", Ui.DangerColor);
        _attack.Pressed += AskOrAttack;
        _endCampaign = Ui.AddButton(rows, "");
        _endCampaign.Pressed += () => EndCampaignChosen?.Invoke();

        var morale = new HBoxContainer();
        Ui.AddLabel(morale).Text = L.T("Morale");
        _morale.MaxValue = Squad.MaxMorale;
        _morale.CustomMinimumSize = new Vector2(180, 0);
        _morale.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _morale.SizeFlagsVertical = SizeFlags.Fill;
        _morale.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Color.FromHtml("5a93c9") });
        morale.AddChild(_morale);
        rows.AddChild(morale);

        var orders = new HBoxContainer();
        _hold = Ui.AddButton(orders, L.T("Hold"));
        _hold.Pressed += () => HoldChosen?.Invoke();
        _retreat = Ui.AddButton(orders, L.T("Retreat"));
        _retreat.Pressed += () => RetreatChosen?.Invoke();
        _dismiss = Ui.AddButton(orders, L.T("Disband"));
        _dismiss.Pressed += () => DismissChosen?.Invoke();
        rows.AddChild(orders);
        _hint = Ui.AddLabel(rows);
        // At the very bottom, because with many messages their panel covers the last lines.
        _members = Ui.AddLabel(rows);
        Visible = false;
    }

    public void ShowSquad(GameState game, Squad? squad)
    {
        Visible = squad is not null;
        if (squad is null)
        {
            _askedId = null;
            return;
        }

        _name.Text = Texts.Name(squad);
        string leader = game.Leader is { IsFemale: true } ? L.T("The leader", "female") : L.T("The leader");
        _state.Text = Texts.Describe(game, squad) + (game.IsLeaderNear(squad) ? L.F($"\n{leader} encourages them.") : "");
        _morale.Value = squad.Morale;
        _members.Text = string.Join("\n", game.GetMembers(squad).Select(m =>
            L.F($"{m.Name}: {m.Health:F0} health{DescribeWeapon(m.Weapon)}")));
        bool isOutOfReach = game.IsOutOfReach(squad);
        _hold.Disabled = squad.IsRouted || isOutOfReach;
        _retreat.Disabled = squad.Order == SquadOrder.Retreat || isOutOfReach;
        // Professional soldiers are discharged individually in the barracks.
        _dismiss.Visible = !squad.IsProfessional;
        _dismiss.Disabled = squad.IsAway;
        _dismiss.Text = squad.IsLevy ? L.T("Send home") : L.T("Disband");
        _dismiss.TooltipText = squad.IsLevy ? L.T("They return to their village immediately. With the next payment new ones arrive as long as you demand troops.") : "";
        bool isGuest = game.IsGuest(squad);
        if (isGuest) _dismiss.TooltipText = L.T("They go home immediately, even if the danger is not over yet.");
        if (game.FindNeighbor(squad.VassalId) is { } home) _state.Text = L.F($"People from {home.Name}\n{(!isGuest ? "" : home.Alliance is null ? L.T("Your lord sends them against the bandits.\n") : L.T("Your ally sends them to help you.\n"))}{_state.Text}");
        ShowCampaign(game, game.FindCampaign(squad.CampaignId));
        _hint.Text = squad.IsEscorting ? L.T("The squad takes no orders\nuntil it returns.")
            : isOutOfReach ? L.T("The squad takes no orders\non the road.") : L.T("Right click: send\nor attack");
        ResetSize();
    }

    private void ShowCampaign(GameState game, Campaign? campaign)
    {
        _campaign.Visible = campaign is not null;
        _endCampaign.Visible = campaign is { State: not CampaignState.Returning };
        _attack.Visible = campaign is { State: CampaignState.Camping };
        _campaignId = campaign?.Id;
        if (!_attack.Visible || _askedId != _campaignId) _askedId = null;
        if (campaign is null || game.FindNeighbor(campaign.NeighborId) is not { } target) return;
        _isWon = target.Battle is { IsWon: true };
        bool isFighting = target.Battle is { IsWon: false };
        bool isGarrison = game.IsGarrison(campaign);
        if (isGarrison || target.Alliance is not null) _attack.Visible = false;
        string trip = target is { Vassalage: null, Alliance: null } ? L.T("Campaign to") : campaign.State == CampaignState.Returning ? L.T("Way home from") : L.T("Protecting");
        _campaign.Text = L.F($"{trip} {target.Name}\nProvisions for {Texts.Days((int)game.GetDaysOfFood(campaign))}, way home {Texts.Days(game.GetTravelDays(target))}");
        _endCampaign.Text = campaign.State == CampaignState.Gathering ? L.T("Cancel campaign") : L.T("Everyone go home");
        if (isGarrison) _campaign.Text = L.F($"Stationed in {target.Name}, way home {Texts.Days(game.GetTravelDays(target))}\nThe village feeds them.");
        if (isFighting && campaign.State == CampaignState.Camping)
        {
            int standing = game.Defenders.Count(d => d.NeighborId == target.Id && d.State == DefenderState.Standing);
            _campaign.Text = L.F($"Battle for {target.Name}!\n{standing} of {target.Battle!.Defenders} are still resisting.");
        }
        else if (_askedId is not null)
        {
            _campaign.Text = L.F($"Really attack {target.Name}?\nAbout {target.Fighters} people would resist.\nReputation: {GameState.AttackReputation:F0}, and no village\nwill ever forget it.{(game.Lord is { } lord && game.KingdomOf(target)?.CapitalId == lord.KingdomId ? L.T("\nIt is a revolt against your lord!") : "")}");
        }
        _attack.Text = _isWon ? L.F($"Decide about {target.Name}") : isFighting ? L.T("Everyone attack") : _askedId is null ? L.T("Attack village") : L.T("Yes, attack!");
        _attack.Disabled = _isWon && target.Battle!.CampaignId != campaign.Id;
        _endCampaign.TooltipText = isGarrison ? L.T("Brings all squads back from this village.") : isFighting ? L.T("Breaks off the fight. Anyone lying wounded in the village is taken captive.") : campaign.State == CampaignState.Gathering ? L.T("The provisions return to storage.")
            : L.T("All squads of this campaign return to the village.\nThey turn back on their own before provisions run out or winter comes.");
    }

    private void AskOrAttack()
    {
        if (_isWon) SettleChosen?.Invoke();
        else if (_attack.Text == L.T("Attack village"))
        {
            _askedId = _campaignId;
            QuestionAsked?.Invoke();
        }
        else
        {
            _askedId = null;
            AttackChosen?.Invoke();
        }
    }

    private static string DescribeWeapon(Weapon weapon) => weapon switch
    {
        Weapon.Bow => L.T(", bow"),
        Weapon.Sword => L.T(", sword"),
        _ => "",
    };
}
