using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows residents and strangers and moves them smoothly between ticks.</summary>
public partial class PeopleLayer : Node2D
{
    private const int TileSize = WorldView.TileSize;
    private const float BubbleHeight = 7f;
    private const float DonkeyGap = 12f;
    private const float SmallestChild = 0.5f;
    private const float LargestChild = 0.85f;

    private readonly Dictionary<int, CreatureSprite> _sprites = [];
    private readonly Dictionary<int, Sprite2D> _bubbles = [];
    private readonly Dictionary<int, (bool IsLeader, bool IsStranger, bool IsMerchant, SoldierKind Soldier)> _roles = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();
    private readonly Sprite2D _target = Sprites.CreateTarget();
    private readonly Sprite2D _squadTarget = Sprites.CreateTarget();
    private readonly Dictionary<int, Polygon2D> _squadMarkers = [];
    private readonly Dictionary<int, Sprite2D> _donkeys = [];
    private readonly Dictionary<int, Sprite2D> _locks = [];
    private readonly Dictionary<int, Sprite2D> _illnesses = [];

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_marker);
        AddChild(_target);
        AddChild(_squadTarget);
    }

    public void ShowPeople(GameState game, float tickFraction, int? selectedId, int? squadId)
    {
        List<Resident> people = game.People.ToList();
        HashSet<int> strangers = game.Strangers.Select(s => s.Id).ToHashSet();
        HashSet<int> captives = game.Captives.Select(c => c.Id).ToHashSet();
        foreach (int id in _sprites.Keys.Except(people.Select(r => r.Id)).ToList())
        {
            _sprites[id].QueueFree();
            _sprites.Remove(id);
            _bubbles.Remove(id);
            _roles.Remove(id);
            _squadMarkers.Remove(id);
            _donkeys.Remove(id);
            _locks.Remove(id);
            _illnesses.Remove(id);
        }

        _marker.Visible = false;
        foreach (Resident resident in people)
        {
            if (!_sprites.TryGetValue(resident.Id, out CreatureSprite? sprite))
            {
                sprite = new CreatureSprite();
                _sprites.Add(resident.Id, sprite);
                AddChild(sprite);
            }
            // Anyone who moves in or becomes leader or soldier looks different afterwards.
            (bool, bool, bool, SoldierKind) role = (resident.IsLeader, strangers.Contains(resident.Id), resident.Id == game.Merchant?.Id, Sprites.GetUniform(resident));
            if (!_roles.TryGetValue(resident.Id, out (bool, bool, bool, SoldierKind) shown) || shown != role)
            {
                Sprites.Show(sprite, resident, role.Item2, role.Item3);
                if (role.Item3) sprite.AddChild(Sprites.CreateCoin());
                if (resident.Id == game.Envoy?.Id || resident.Id == game.Messenger?.Id) sprite.AddChild(Sprites.CreateScroll());
                _roles[resident.Id] = role;
            }
            bool isInDanger = !resident.IsFit || resident.Health < resident.MaxHealth && resident.SquadId != 0 || resident.Activity is Activity.Fleeing or Activity.Fighting or Activity.FollowingAttackOrder;
            sprite.ShowCreature(resident, tickFraction, showsHealth: isInDanger && !captives.Contains(resident.Id), isLying: resident.Activity == Activity.Down);
            sprite.Scale = resident.IsChild ? GetSize(game, resident) : Vector2.One;
            ShowSign(_locks, sprite, resident.Id, captives.Contains(resident.Id), Sprites.CreateLock);
            ShowSign(_illnesses, sprite, resident.Id, resident.IsSick, Sprites.CreateIllness);
            ShowSquadMarker(sprite, resident, squadId);
            ShowDonkey(sprite, resident);

            if (resident.Id != selectedId) continue;
            _marker.Visible = true;
            float bubble = game.Strangers.Any(s => s.Id == selectedId && s.IsOpenToTalk) || game.Merchant?.Id == selectedId || game.Envoy?.Id == selectedId || game.Messenger?.Id == selectedId || captives.Contains(resident.Id) ? BubbleHeight : 0;
            _marker.Position = sprite.Position + new Vector2(0, -TileSize - 2 - bubble);
        }

        ShowBubbles(game.Strangers);
        ShowTarget(game.Leader);
        // An attack is visible at the enemy, so there is a ground marker only when holding.
        Squad? squad = game.Squads.FirstOrDefault(s => s.Id == squadId);
        _squadTarget.Visible = squad?.Order == SquadOrder.Hold;
        if (_squadTarget.Visible) _squadTarget.Position = WorldView.ToPixel(squad!.Position);
    }

    /// <returns>Where somebody stands, or null if they are not in the picture.</returns>
    public Vector2? FindPlace(int id) => _sprites.TryGetValue(id, out CreatureSprite? sprite) ? sprite.Position : null;

    public IReadOnlyList<Vector2> Places => _sprites.Values.Select(s => s.Position).ToList();

    /// <returns>The number of the frontmost person at this place in the world, or null.</returns>
    public int? FindAt(Vector2 worldPosition) => CreatureSprite.FindAt(_sprites, worldPosition);

    /// <summary>A speech bubble shows who can be talked to. It disappears once they have moved in.</summary>
    private void ShowBubbles(IReadOnlyList<Stranger> strangers)
    {
        foreach (Sprite2D bubble in _bubbles.Values) bubble.Visible = false;
        foreach (Stranger stranger in strangers)
        {
            if (!stranger.IsOpenToTalk) continue;
            if (!_bubbles.TryGetValue(stranger.Id, out Sprite2D? bubble))
            {
                bubble = Sprites.CreateBubble();
                _bubbles.Add(stranger.Id, bubble);
                _sprites[stranger.Id].AddChild(bubble);
            }
            bubble.Visible = true;
        }
    }

    /// <summary>Everyone in the selected squad carries an arrow.</summary>
    private void ShowSquadMarker(CreatureSprite sprite, Resident resident, int? squadId)
    {
        bool isSelected = resident.SquadId != 0 && resident.SquadId == squadId;
        if (!_squadMarkers.TryGetValue(resident.Id, out Polygon2D? marker))
        {
            if (!isSelected) return;
            marker = Sprites.CreateMarker();
            marker.Position = new Vector2(0, -CreatureSprite.Height - 4);
            sprite.AddChild(marker);
            _squadMarkers[resident.Id] = marker;
        }
        marker.Visible = isSelected;
    }

    /// <summary>Children start at half the height of an adult and grow with the years.</summary>
    private static Vector2 GetSize(GameState game, Resident child) => Vector2.One * Mathf.Lerp(SmallestChild, LargestChild, Mathf.Clamp(child.AgeAt(game.Date) / (float)Resident.AdultAge, 0, 1));

    /// <summary>Signs above the head: a lock for captives, a drop for the ill.</summary>
    private static void ShowSign(Dictionary<int, Sprite2D> signs, CreatureSprite sprite, int id, bool isVisible, Func<Sprite2D> create)
    {
        if (!signs.TryGetValue(id, out Sprite2D? sign))
        {
            if (!isVisible) return;
            sign = create();
            sprite.AddChild(sign);
            signs[id] = sign;
        }
        sign.Visible = isVisible;
    }

    /// <summary>Every carrier leads a donkey walking behind them.</summary>
    private void ShowDonkey(CreatureSprite sprite, Resident resident)
    {
        bool hasDonkey = !resident.IsEscort && resident.CaravanId != 0 && (resident.IsTravelling || resident.Activity == Activity.Loading);
        if (!_donkeys.TryGetValue(resident.Id, out Sprite2D? donkey))
        {
            if (!hasDonkey) return;
            donkey = Sprites.CreateDonkey(resident.Look);
            sprite.AddChild(donkey);
            _donkeys[resident.Id] = donkey;
        }
        donkey.Visible = hasDonkey;
        donkey.FlipH = sprite.FlipH;
        donkey.Position = new Vector2(sprite.FlipH ? DonkeyGap : -DonkeyGap, 0);
    }

    private void ShowTarget(Resident? leader)
    {
        _target.Visible = leader?.Activity == Activity.FollowingOrder;
        if (_target.Visible) _target.Position = WorldView.ToPixel(leader!.Destination);
    }
}
