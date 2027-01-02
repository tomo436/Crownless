using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Overview map of the whole world. A click moves the camera to that place.</summary>
public partial class MapPanel : PanelContainer
{
    private const float PictureSize = 512, SideWidth = 190;
    private static readonly Color VillageColor = Colors.Gold, LeaderColor = Colors.White;
    private static readonly Color NeighborColor = Color.FromHtml("ffa3d1"), RuinColor = Color.FromHtml("8a8088");
    private const int NameSize = Style.TextSize;

    /// <summary>Place of the allies in the second part of the legend, after your realm and the kingdoms.</summary>
    private const int AllyIndex = Kingdom.MaxCount + 1;
    private static readonly Color AllyColor = Color.FromHtml("4fe3a5");
    private static readonly Color StrangerColor = Color.FromHtml("7fe0ff"), CampColor = Color.FromHtml("ff4a3a"), CaravanColor = Color.FromHtml("d8ff4f"), CampaignColor = Color.FromHtml("6fa8ff");

    private readonly TextureRect _picture = new();
    private readonly Control _markers = new() { MouseFilter = MouseFilterEnum.Ignore };
    private Button _settle = null!;
    private GameState? _game;
    private WorldMap? _drawnMap;
    private Season _drawnSeason;
    private Rect2 _view;

    /// <summary>Second part of the legend: your realm and the foreign ones, only as far as they exist.</summary>
    private readonly List<Label> _realms = [];

    /// <summary>Place in the world that was clicked.</summary>
    public event Action<Vector2>? PlaceChosen;
    public event Action? CloseChosen;

    /// <summary>Look for a place for a daughter village.</summary>
    public event Action? SettlingChosen;

    private Color RealmColor => _game?.Realm is { } realm ? Ui.RealmColors[realm.Color] : NeighborColor;

    private float Scaling => PictureSize / Math.Max(_game!.Map.Width, _game.Map.Height);

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        var halves = new HBoxContainer();
        halves.AddThemeConstantOverride("separation", 12);
        rows.AddChild(halves);
        // Everything else stands beside the picture, so that the map fits between the bar and the tabs.
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(SideWidth, 0) };
        halves.AddChild(side);
        Ui.AddTitle(side, L.T("Overview map"));

        _picture.CustomMinimumSize = new Vector2(PictureSize, PictureSize);
        _picture.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _picture.StretchMode = TextureRect.StretchModeEnum.KeepAspect;
        _picture.MouseFilter = MouseFilterEnum.Stop;
        // Otherwise it would be as wide as the legend, and clicks beside it would point outside the map.
        _picture.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _picture.GuiInput += OnPictureInput;
        halves.AddChild(_picture);
        _picture.AddChild(_markers);
        _markers.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _markers.Draw += DrawMarkers;

        foreach ((string name, Color color) in new[] { (L.T("Village"), VillageColor), (L.T("Leader"), LeaderColor), (L.T("Neighbours"), NeighborColor), (L.T("Caravans"), CaravanColor), (L.T("Campaigns"), CampaignColor), (L.T("Strangers"), StrangerColor), (L.T("Enemies"), CampColor) })
        {
            AddLine(side, color).Text = name;
        }
        side.AddChild(new HSeparator());
        for (int i = 0; i <= AllyIndex; i++) _realms.Add(AddLine(side, Colors.White));
        side.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _settle = Ui.AddButton(side, L.T("Found a village"));
        _settle.Pressed += () => SettlingChosen?.Invoke();
        Ui.AddButton(side, L.T("Close")).Pressed += () => CloseChosen?.Invoke();
        Ui.PlaceTopRight(this);
        Visible = false;
    }

    /// <param name="view">The visible part of the world.</param>
    public void ShowState(GameState game, Rect2 view)
    {
        if (!Visible) return;
        _game = game;
        _view = view;
        SettleProblem problem = game.CheckNewVillage();
        _settle.Disabled = problem != SettleProblem.None;
        _settle.TooltipText = problem == SettleProblem.None ? L.T("Sends people from your village to a place of your choice.\nThe new village becomes your vassal.") : Texts.Describe(problem);
        ShowRealm(0, game.Vassals.Any() ? L.T("Your realm") : null, RealmColor);
        for (int i = 0; i < Kingdom.MaxCount; i++)
        {
            Kingdom? kingdom = game.Kingdoms.FirstOrDefault(k => k.Color == i);
            ShowRealm(i + 1, kingdom is null ? null : DescribeKingdom(game, kingdom), Ui.KingdomColors[i]);
        }
        ShowRealm(AllyIndex, game.Allies.Any() ? L.T("Allies") : null, AllyColor);
        // Only redrawn when opened and when the season changes, not in every tick.
        if (_drawnMap != game.Map || _drawnSeason != game.Date.Season) DrawPicture(game);
        _markers.QueueRedraw();
        // Wrapped lines only know their height after the first layout.
        if (Size.Y > GetCombinedMinimumSize().Y) ResetSize();
    }

    private static string DescribeKingdom(GameState game, Kingdom kingdom)
    {
        string capital = game.FindNeighbor(kingdom.CapitalId)!.Name;
        return game.HasPact ? L.F($"Kingdom of {capital}, in a pact against you") : game.WarOf(kingdom) is not null ? L.F($"Kingdom of {capital}, at war") : L.F($"Kingdom of {capital}");
    }

    private void ShowRealm(int index, string? name, Color color)
    {
        Label label = _realms[index];
        var line = label.GetParent<Control>();
        line.Visible = name is not null;
        line.GetChild<ColorRect>(0).Color = color;
        label.Text = name;
    }

    /// <summary>A coloured box and the text beside it.</summary>
    private static Label AddLine(Container parent, Color color)
    {
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 8);
        line.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        parent.AddChild(line);
        Label label = Ui.AddLabel(line);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }

    public void Toggle(GameState game, Rect2 view)
    {
        Visible = !Visible;
        _drawnMap = null;
        ShowState(game, view);
    }

    private void DrawPicture(GameState game)
    {
        WorldMap map = game.Map;
        _drawnMap = map;
        _drawnSeason = game.Date.Season;
        // Determine every occurring colour only once.
        int terrains = Enum.GetValues<Terrain>().Length;
        Color[] colors = Enum.GetValues<Biome>().SelectMany(b => Enum.GetValues<Terrain>().SelectMany(t =>
            new[] { Palettes.GetMapColor(_drawnSeason, b, t, false), Palettes.GetMapColor(_drawnSeason, b, t, true) })).ToArray();

        var pixels = new byte[map.Width * map.Height * 3];
        for (int i = 0; i < map.Width * map.Height; i++)
        {
            int x = i % map.Width, y = i / map.Width;
            Color color = colors[((int)map.GetBiome(new TilePos(x, y)) * terrains + (int)map.GetTerrain(x, y)) * 2 + (map.HasTree(x, y) ? 1 : 0)];
            pixels[i * 3] = (byte)color.R8;
            pixels[i * 3 + 1] = (byte)color.G8;
            pixels[i * 3 + 2] = (byte)color.B8;
        }
        _picture.Texture = ImageTexture.CreateFromImage(Image.CreateFromData(map.Width, map.Height, false, Image.Format.Rgb8, pixels));
    }

    private void DrawMarkers()
    {
        if (_game is null) return;
        // The lines to the capital first, so that they lie below all dots.
        foreach (Neighbor vassal in _game.Vassals) DrawBond(_game.Map.Start, vassal.Center, RealmColor);
        foreach (Kingdom kingdom in _game.Kingdoms)
        {
            foreach (Neighbor vassal in _game.VassalsOf(kingdom)) DrawBond(_game.FindNeighbor(kingdom.CapitalId)!.Center, vassal.Center, Ui.KingdomColors[kingdom.Color]);
        }
        if (_game.Lord is { } lord && _game.FindKingdom(lord.KingdomId) is { } ruler) DrawBond(_game.FindNeighbor(lord.KingdomId)!.Center, _game.Map.Start, Ui.KingdomColors[ruler.Color]);
        foreach (War war in _game.Wars) _markers.DrawDashedLine(ToPicture(_game.FindNeighbor(war.Attacker.KingdomId)!.Center), ToPicture(_game.FindNeighbor(war.Defender.KingdomId)!.Center), CampColor, 3, 8);
        foreach (Neighbor neighbor in _game.Neighbors) DrawNeighbor(neighbor);
        foreach (Settlers settlers in _game.Settlers) DrawMarker(settlers.Tile, settlers.AreYours ? CaravanColor : NeighborColor, 3);
        foreach (var stranger in _game.Strangers) DrawMarker(stranger.Person.Tile, StrangerColor, 3);
        if (_game.Merchant is { } merchant) DrawMarker(merchant.Person.Tile, StrangerColor, 3);
        if (_game.Envoy is { } envoy) DrawMarker(envoy.Person.Tile, StrangerColor, 3);
        if (_game.Messenger is { } messenger) DrawMarker(messenger.Person.Tile, StrangerColor, 3);
        if (_game.Camp is { } camp) DrawMarker(camp.Position, CampColor, 5);
        if (_game.Lord is { } master && _game.FindKingdom(master.KingdomId) is { } above) DrawMarker(_game.Map.Start, Ui.KingdomColors[above.Color], 11);
        if (_game.Realm is { } realm && _game.Vassals.Any())
        {
            DrawMarker(_game.Map.Start, RealmColor, 8);
            DrawName(realm.Name, _game.Map.Start);
        }
        DrawMarker(_game.Map.Start, VillageColor, 5);
        foreach (Caravan caravan in _game.Caravans)
        {
            if (_game.GetMembers(caravan).FirstOrDefault() is { } first) DrawMarker(first.Tile, caravan.IsUnderAttack ? CampColor : CaravanColor, 3);
        }
        foreach (Campaign campaign in _game.Campaigns)
        {
            if (_game.GetMembers(campaign).FirstOrDefault() is { } first) DrawMarker(first.Tile, CampaignColor, 3);
        }
        foreach (Kingdom kingdom in _game.Kingdoms)
        {
            if (kingdom.March is { HasStarted: true } march) DrawMarker(march.Tile, Ui.KingdomColors[kingdom.Color], 4);
        }
        if (_game.Invaders.FirstOrDefault(i => i.State == DefenderState.Standing) is { } invader) DrawMarker(invader.Tile, CampColor, 4);
        if (_game.Leader is { } leader) DrawMarker(leader.Tile, LeaderColor, 3);
        float scale = Scaling / WorldView.TileSize;
        _markers.DrawRect(new Rect2(_view.Position * scale, _view.Size * scale).Intersection(new Rect2(0, 0, PictureSize, PictureSize)), Colors.White, false, 1);
    }

    private void DrawBond(TilePos capital, TilePos vassal, Color color)
    {
        _markers.DrawLine(ToPicture(capital), ToPicture(vassal), Colors.Black, 5);
        _markers.DrawLine(ToPicture(capital), ToPicture(vassal), color, 3);
    }

    /// <summary>Free villages are small, vassals larger and capitals largest.</summary>
    private void DrawNeighbor(Neighbor neighbor)
    {
        Kingdom? kingdom = _game!.KingdomOf(neighbor);
        (Color color, float radius) = neighbor.IsAbandoned ? (RuinColor, 4)
            : neighbor.Vassalage is not null ? (RealmColor, 6)
            : kingdom is not null ? (Ui.KingdomColors[kingdom.Color], kingdom.CapitalId == neighbor.Id ? 8 : 6)
            : (NeighborColor, 4);
        if (neighbor.Alliance is not null) DrawMarker(neighbor.Center, AllyColor, radius + 3);
        DrawMarker(neighbor.Center, color, radius);
        DrawName(neighbor.Name, neighbor.Center);
    }

    private void DrawName(string name, TilePos tile)
    {
        Font font = _markers.GetThemeDefaultFont();
        float width = font.GetStringSize(name, fontSize: NameSize).X;
        // Below the dot, but never beyond the edge of the map.
        var place = new Vector2(Mathf.Clamp(tile.X * Scaling - width / 2, 2, PictureSize - width - 2), tile.Y * Scaling + 18);
        _markers.DrawStringOutline(font, place, name, fontSize: NameSize, size: 4, modulate: Colors.Black);
        _markers.DrawString(font, place, name, fontSize: NameSize);
    }

    private Vector2 ToPicture(TilePos tile) => new Vector2(tile.X + 0.5f, tile.Y + 0.5f) * Scaling;

    private void DrawMarker(TilePos tile, Color color, float radius)
    {
        Vector2 center = ToPicture(tile);
        _markers.DrawRect(new Rect2(center - Vector2.One * (radius + 1), Vector2.One * (radius + 1) * 2), Colors.Black);
        _markers.DrawRect(new Rect2(center - Vector2.One * radius, Vector2.One * radius * 2), color);
    }

    private void OnPictureInput(InputEvent @event)
    {
        if (_game is null || @event is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
        PlaceChosen?.Invoke(click.Position / Scaling * WorldView.TileSize);
    }
}
