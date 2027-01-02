using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Selects what was clicked and jumps to what messages, lists and the overview map point at.</summary>
public sealed class Navigator(Session session) : IControl
{
    private GameState Game => session.Game;
    private Selection Selection => session.Selection;

    /// <summary>The vassal the realm panel shows.</summary>
    public Neighbor? SelectedVassal => Selection.VassalId is null ? null : Game.Vassals.FirstOrDefault(v => v.Id == Selection.VassalId) ?? Game.Vassals.FirstOrDefault();

    public void Connect(Hud hud)
    {
        hud.VillageTab.ResidentChosen += ShowPerson;
        hud.VillageTab.WorkplaceChosen += ShowWorkplace;
        hud.TroopsTab.SquadChosen += ShowSquad;
        hud.TroopsTab.CaptivesChosen += () => ShowCaptives(areOurs: false);
        hud.RealmTab.WarChosen += ShowWar;
        hud.RealmTab.CaravanChosen += ShowCaravan;
        hud.RealmTab.VillageChosen += ShowVillage;
        hud.RealmTab.RealmChosen += () => ShowRealm(0);
        hud.RealmTab.LordChosen += ShowLord;
        hud.RealmTab.SettlersChosen += () =>
        {
            if (Game.Settlers.FirstOrDefault(s => s.AreYours) is { } settlers) ShowColumn(settlers);
        };

        hud.NoticePanel.FireChosen += ShowStructure;
        hud.NoticePanel.SickChosen += ShowNextPatient;
        hud.NoticePanel.StrangerChosen += ShowPerson;
        hud.NoticePanel.MerchantChosen += ShowPerson;
        hud.NoticePanel.AnimalChosen += kind => ShowEnemy(Game.Animals.FirstOrDefault(a => a.Kind == kind));
        hud.NoticePanel.RaiderChosen += () => ShowEnemy(Game.Bandits.FirstOrDefault(b => b.CaravanId == 0 && (b.State == BanditState.Raiding || b.Carrying is not null)));
        hud.NoticePanel.CampChosen += ShowCamp;
        hud.NoticePanel.CaravanChosen += ShowCaravan;
        hud.NoticePanel.CaptivesChosen += () => ShowCaptives(areOurs: true);
        hud.NoticePanel.EnvoyChosen += ShowEnvoy;
        hud.NoticePanel.MessengerChosen += ShowMessenger;
        hud.NoticePanel.PleaChosen += ShowVillage;
        hud.NoticePanel.ArmyChosen += ShowArmy;
        hud.NoticePanel.MarchChosen += () =>
        {
            if (Game.Kingdoms.FirstOrDefault(k => k.March is { IsWar: false }) is { } kingdom) ShowMarch(kingdom);
        };

        hud.MapChosen += ToggleMap;
        hud.MapPanel.CloseChosen += ToggleMap;
        hud.MapPanel.PlaceChosen += place =>
        {
            ToggleMap();
            ShowPlace(place);
        };

        hud.ColumnPanel.TargetChosen += tile => ShowPlace(WorldView.ToPixel(tile));
        hud.MessengerPanel.VillageChosen += ShowVillage;
        hud.CaptivePanel.NextChosen += ShowPerson;
    }

    /// <summary>Selects what is at this place, people before buildings.</summary>
    public void Select(Vector2 worldPosition)
    {
        Selection.CaravanPostId = null;
        Selection.CampaignTargetId = null;
        Selection.VassalId = null;
        Selection.IsLord = false;
        Selection.PersonId = session.World.FindPersonAt(worldPosition);
        Selection.EnemyId = Selection.PersonId is null ? session.World.FindEnemyAt(worldPosition) : null;
        Selection.Column = Selection.PersonId is null && Selection.EnemyId is null ? session.World.FindColumnAt(worldPosition) : null;
        bool isPlace = Selection.PersonId is null && Selection.EnemyId is null && Selection.Column is null;
        Selection.StructureId = isPlace ? session.World.FindStructureAt(worldPosition) : null;
        Selection.IsCamp = isPlace && IsCampAt(worldPosition);
        Selection.NeighborId = isPlace && Selection.StructureId is null && !Selection.IsCamp ? FindNeighborAt(worldPosition)?.Id : null;
        // Anyone who belongs to a squad stands for the whole squad.
        int squadId = Game.Residents.FirstOrDefault(r => r.Id == Selection.PersonId)?.SquadId ?? 0;
        Selection.SquadId = squadId == 0 ? null : squadId;
        if (Selection.SquadId is not null) Selection.PersonId = null;
        session.ShowState();
    }

    public bool IsCampAt(Vector2 worldPosition) => Game.Camp is { } camp && camp.Contains(WorldView.ToTile(worldPosition));

    private Neighbor? FindNeighborAt(Vector2 worldPosition) => Game.Neighbors.FirstOrDefault(n => n.Contains(WorldView.ToTile(worldPosition)));

    public void ToggleMap()
    {
        session.Hud.MapPanel.Toggle(Game, session.Camera.VisibleWorld);
        session.ShowState();
    }

    public void ShowPerson(int id)
    {
        session.Cancel();
        Selection.PersonId = id;
        if (Game.People.FirstOrDefault(p => p.Id == id) is { } person) session.JumpTo(person.Tile);
        session.ShowState();
    }

    public void ShowStructure(int id)
    {
        if (Game.Map.FindStructure(id) is not { } structure) return;
        session.Cancel();
        Selection.StructureId = id;
        session.JumpTo(structure.Position);
        session.ShowState();
    }

    public void ShowSquad(int id)
    {
        session.Cancel();
        if (Game.Squads.FirstOrDefault(s => s.Id == id) is not { } squad) return;
        Selection.SquadId = id;
        if (Game.GetMembers(squad).FirstOrDefault() is { } member) session.JumpTo(member.Tile);
        session.ShowState();
    }

    public void ShowNeighbor(Neighbor neighbor)
    {
        session.Cancel();
        Selection.NeighborId = neighbor.Id;
        session.JumpTo(neighbor.Center);
        session.ShowState();
    }

    public void ShowVillage(int id)
    {
        if (Game.FindNeighbor(id) is { } village) ShowNeighbor(village);
    }

    /// <summary>Jumps to an army or a group of settlers on the road.</summary>
    public void ShowColumn(Column column)
    {
        session.Cancel();
        Selection.Column = column;
        session.JumpTo(column.Tile);
        session.ShowState();
    }

    public void ShowRealm(int vassalId)
    {
        session.Cancel();
        Selection.VassalId = vassalId;
        session.ShowState();
    }

    public void ShowLord()
    {
        session.Cancel();
        Selection.IsLord = true;
        session.ShowState();
    }

    public void ShowEnvoy()
    {
        if (Game.Envoy is { } envoy) ShowPerson(envoy.Id);
    }

    public void ShowMessenger()
    {
        if (Game.Messenger is { } messenger) ShowPerson(messenger.Id);
    }

    /// <summary>Jumps to the army marching against the village, or to its capital while it is still gathering.</summary>
    public void ShowArmy()
    {
        if (Game.Invaders.FirstOrDefault(i => i.State == DefenderState.Standing) is { } invader) ShowEnemy(invader);
        else if (Game.Invasion is { } army && Game.FindNeighbor(army.KingdomId) is { } capital) ShowNeighbor(capital);
    }

    /// <summary>Selects a village if there is one here, but not while a place for a new one is being chosen.</summary>
    private void ShowPlace(Vector2 worldPosition)
    {
        if (!session.SitePreview.IsChoosing && FindNeighborAt(worldPosition) is { } neighbor) ShowNeighbor(neighbor);
        else session.Camera.JumpTo(worldPosition);
    }

    private void ShowWorkplace(StructureKind kind)
    {
        if (Workplaces.FindBest(Game, kind) is { } structure) ShowStructure(structure.Id);
    }

    /// <summary>Every call shows the next one.</summary>
    private void ShowNextPatient()
    {
        List<Resident> sick = Game.Residents.Where(r => r.IsSick).ToList();
        if (sick.Count > 0) ShowPerson(sick[(sick.FindIndex(r => r.Id == Selection.PersonId) + 1) % sick.Count].Id);
    }

    private void ShowEnemy(Enemy? enemy)
    {
        if (enemy is null) return;
        session.Cancel();
        Selection.EnemyId = enemy.Id;
        session.JumpTo(enemy.Tile);
        session.ShowState();
    }

    private void ShowCamp()
    {
        if (Game.Camp is not { } camp) return;
        session.Cancel();
        Selection.IsCamp = true;
        session.JumpTo(camp.Position);
        session.ShowState();
    }

    private void ShowCaravan(int id)
    {
        if (Game.FindCaravan(id) is { } caravan && Game.GetMembers(caravan).FirstOrDefault() is { } first) ShowPerson(first.Id);
    }

    private void ShowCaptives(bool areOurs)
    {
        if (Game.Captives.FirstOrDefault(c => c.IsOurs == areOurs) is { } captive) ShowPerson(captive.Id);
    }

    /// <summary>Jumps to the army of a kingdom, or to its destination while it is still gathering.</summary>
    private void ShowMarch(Kingdom kingdom)
    {
        if (kingdom.March is not { } march) return;
        if (!march.HasStarted)
        {
            ShowNeighbor(Game.FindNeighbor(march.VillageId)!);
            return;
        }
        ShowColumn(march);
    }

    /// <summary>Jumps from one army of the war to the next. If none is on the road, the overview map shows the opponents.</summary>
    private void ShowWar()
    {
        List<Kingdom> marching = Game.Kingdoms.Where(k => k.March is { IsWar: true, HasStarted: true }).ToList();
        if (marching.Count > 0) ShowMarch(marching[(marching.FindIndex(k => k.March == Selection.Column) + 1) % marching.Count]);
        else ToggleMap();
    }
}
