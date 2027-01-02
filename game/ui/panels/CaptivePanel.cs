using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Shows a captive, held by us or in a foreign village, and what can be done for them.</summary>
public partial class CaptivePanel : PanelContainer
{
    private Label _name = null!, _details = null!;
    private Button _release = null!, _ransom = null!, _persuade = null!, _next = null!;
    private int _nextId;

    public event Action? ReleaseChosen;
    public event Action? RansomChosen;
    public event Action? PersuadeChosen;
    public event Action<int>? NextChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);
        _release = Ui.AddButton(rows, L.T("Release"));
        _release.TooltipText = L.T("Raises your reputation and reconciles their village a little.");
        _release.Pressed += () => ReleaseChosen?.Invoke();
        _ransom = Ui.AddButton(rows, "");
        _ransom.Pressed += () => RansomChosen?.Invoke();
        _persuade = Ui.AddButton(rows, "");
        _persuade.TooltipText = L.T("Asks them to move to your village. Charisma and reputation help.\nAfter two refusals it is over.");
        _persuade.Pressed += () => PersuadeChosen?.Invoke();
        _next = Ui.AddButton(rows, L.T("Next captive"));
        _next.Pressed += () => NextChosen?.Invoke(_nextId);
        Visible = false;
    }

    public void ShowCaptive(GameState game, Captive? captive)
    {
        Visible = captive is not null;
        if (captive is null || game.FindNeighbor(captive.NeighborId) is not { } village) return;

        _name.Text = captive.Person.Name;
        bool isOnRoad = captive.CampaignId != 0;
        int price = game.GetRansom(captive), chance = game.GetChance(captive);
        string days = Texts.InDays(game.Date.DaysUntil(captive.EndTick));
        _details.Text = L.F($"Aged {captive.Person.AgeAt(game.Date)}{(captive.Person.IsWounded ? L.T(", wounded") : "")}\n") + (captive.IsOurs
            ? L.F($"Held captive in {village.Name}.\nAnyone not ransomed within {days}\nstays there forever.")
            : L.F($"Fought for {village.Name}.\n") + (isOnRoad ? L.T("On the way to your village.") : L.F($"Eats with you and may\nleave in {days}.")));
        _release.Visible = _persuade.Visible = !captive.IsOurs;
        _release.Disabled = isOnRoad;
        _ransom.Text = captive.IsOurs ? L.F($"Pay ransom ({price} gold)") : price == 0 ? L.T("Ransom: The village cannot pay") : L.F($"Return for ransom ({price} gold)");
        _ransom.Disabled = captive.IsOurs ? game.Stock[Resource.Gold] < price : isOnRoad || price == 0;
        _ransom.TooltipText = captive.IsOurs ? L.T("Then heads home with provisions.") : L.T("Returns to their village.");
        _persuade.Text = chance == 0 && !isOnRoad ? L.T("Does not want to stay with you") : isOnRoad ? L.T("Persuade to stay") : L.F($"Persuade to stay ({chance}%)");
        _persuade.Disabled = chance == 0;

        int[] group = game.Captives.Where(c => c.IsOurs == captive.IsOurs).Select(c => c.Id).ToArray();
        _next.Visible = group.Length > 1;
        _nextId = group[(Array.IndexOf(group, captive.Id) + 1) % group.Length];
        ResetSize();
    }
}
