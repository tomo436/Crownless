using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Draws a world: ground at the bottom, above it trees, buildings and figures sorted by depth.</summary>
public partial class WorldView : Node2D
{
    public const int TileSize = 16;

    private static readonly Texture2D[] TreeTextures = TreeTiles.CreateTextures();
    private static readonly Texture2D[] PlantTextures = PlantTiles.CreateTextures();

    private readonly WorldMap _map;
    private readonly SeasonMaterial _treeMaterial = new("foliage", TreeTextures);
    private readonly SeasonMaterial _plantMaterial = new("foliage", PlantTextures);
    private readonly Ground _ground;
    private readonly Node2D _objects = new() { YSortEnabled = true };
    private readonly Mountains _mountains;
    private readonly TileMapLayer _plants, _crops, _deposits, _trees;
    private readonly StructureLayer _structures = new();
    private readonly PeopleLayer _people = new();
    private readonly EnemyLayer _enemies = new();
    private readonly CampLayer _camp = new();
    private readonly CampaignLayer _campaigns = new();
    private readonly NeighborLayer _neighbors = new();
    private readonly ColumnLayer _columns = new();
    private readonly ArrowLayer _arrows = new();
    private readonly Critters _critters;
    private readonly LifeSigns _life = new();
    private readonly DayLight _light = new();

    /// <summary>How trodden every tile is, and where buildings stand. Empty until the first state was shown.</summary>
    private byte[] _worn = [];
    private HashSet<TilePos> _occupied = [];
    private int _trailState;

    public WorldView(WorldMap map)
    {
        _map = map;
        _critters = new Critters(map);
        _ground = new Ground(map) { ZIndex = -1 };
        _mountains = new Mountains(map, _objects);
        _plants = new TileMapLayer { TileSet = PlantTiles.CreateTileSet(PlantTextures[0]), Material = _plantMaterial.Material, ZIndex = -1 };
        _plantMaterial.Material.SetShaderParameter("cell_width", TileSize);
        _plantMaterial.Material.SetShaderParameter("cell_height", TileSize);
        _plantMaterial.Material.SetShaderParameter("swaying_columns", PlantTiles.Swaying);
        _crops = new TileMapLayer { TileSet = GroundTiles.CreateCropTileSet(), ZIndex = -1 };
        _deposits = new TileMapLayer { TileSet = Sprites.CreateDepositTileSet(), ZIndex = -1 };
        _trees = new TileMapLayer
        {
            TileSet = TreeTiles.CreateTileSet(TreeTextures[0]),
            Material = _treeMaterial.Material,
            YSortEnabled = true,
        };
    }

    // Godot needs a constructor without parameters.
    private WorldView() : this(WorldGenerator.Generate(0)) { }

    public Vector2 PixelSize => new(_map.Width * TileSize, _map.Height * TileSize);

    public Vector2 StartPixel => ToPixel(_map.Start);

    public override void _Ready()
    {
        for (int y = 0; y < _map.Height; y++)
        {
            for (int x = 0; x < _map.Width; x++) DrawTile(x, y);
        }
        _map.TakeChangedTiles(); // Already drawn.

        AddChild(_ground);
        AddChild(_plants);
        AddChild(_crops);
        AddChild(_deposits);
        AddChild(_mountains);
        AddChild(_objects);
        _objects.AddChild(_trees);
        _objects.AddChild(_structures);
        _objects.AddChild(_people);
        _objects.AddChild(_enemies);
        _objects.AddChild(_camp);
        _objects.AddChild(_campaigns);
        _objects.AddChild(_neighbors);
        _objects.AddChild(_columns);
        _objects.AddChild(_critters);
        AddChild(_arrows);
        AddChild(_life);
        AddChild(new Clouds(_map));
        AddChild(_light);
    }

    /// <summary>Shows everything that changes at most once per tick.</summary>
    public void ShowState(GameState game, int? selectedStructureId, bool isCampSelected, int? neighborId)
    {
        foreach (TilePos tile in _map.TakeChangedTiles())
        {
            var cell = new Vector2I(tile.X, tile.Y);
            bool isFelled = _trees.GetCellSourceId(cell) >= 0 && !_map.HasTree(tile.X, tile.Y);
            DrawTile(tile.X, tile.Y);
            _crops.EraseCell(cell);
            if (!isFelled) continue;
            _plants.SetCell(cell, 0, PlantTiles.Find(Plant.Stump, _map.GetBiome(tile)));
            _life.Fell(ToPixel(tile), Palettes.GetMapColor(game.Date.Season, _map.GetBiome(tile), Terrain.Grass, hasTree: true));
        }
        ShowTrails(game);
        _ground.Show(game.Date);
        _mountains.Show(game.Date);
        _treeMaterial.Show(game.Date);
        _plantMaterial.Show(game.Date);
        _structures.ShowStructures(game, selectedStructureId);
        _camp.ShowCamp(game.Camp, isCampSelected);
        _campaigns.ShowCampaigns(game);
        _neighbors.ShowNeighbors(game, neighborId);
        foreach (Structure structure in _map.Structures) DrawCrops(structure, game.Date.Season);
    }

    /// <param name="tickFraction">Elapsed share of the next tick, for smooth movement.</param>
    public void ShowCreatures(GameState game, float tickFraction, int? personId, int? enemyId, int? squadId, Column? column)
    {
        _people.ShowPeople(game, tickFraction, personId, squadId);
        _enemies.ShowEnemies(game, tickFraction, enemyId);
        _neighbors.ShowFigures(game, tickFraction);
        _columns.ShowColumns(game, tickFraction, column);
    }

    /// <summary>Everything that is only for show: light, animals and small signs of life.</summary>
    public void ShowLife(GameState game, float tickFraction, GameSpeed speed, double delta)
    {
        _light.Show(game.Date, tickFraction, speed, delta);
        _critters.Show(game.Date.Season, _people.Places, WorldTime.Delta);
        _life.Show(game, _people.FindPlace, speed != GameSpeed.Paused, WorldTime.Delta);
    }

    public void ShowBlows(GameState game, IReadOnlyList<Blow> blows) => _arrows.Add(game, blows);

    /// <returns>The number of the animal or bandit at this place in the world, or null.</returns>
    public int? FindEnemyAt(Vector2 worldPosition) => _enemies.FindAt(worldPosition);

    /// <returns>The army or group of settlers at this place in the world, or null.</returns>
    public Column? FindColumnAt(Vector2 worldPosition) => _columns.FindAt(worldPosition);

    /// <returns>The number of the person at this place in the world, or null.</returns>
    public int? FindPersonAt(Vector2 worldPosition) => _people.FindAt(worldPosition);

    /// <returns>The number of the building at this place in the world, or null.</returns>
    public int? FindStructureAt(Vector2 worldPosition)
    {
        return _map.FindStructureAt(ToTile(worldPosition))?.Id;
    }

    public static TilePos ToTile(Vector2 worldPosition)
    {
        Vector2 tile = (worldPosition / TileSize).Floor();
        return new TilePos((int)tile.X, (int)tile.Y);
    }

    /// <returns>The centre of the tile.</returns>
    public static Vector2 ToPixel(TilePos tile) => new Vector2(tile.X + 0.5f, tile.Y + 0.5f) * TileSize;

    private void DrawTile(int x, int y)
    {
        var cell = new Vector2I(x, y);
        int variant = Variant(x, y);
        Biome biome = _map.GetBiome(new TilePos(x, y));
        _ground.SetTile(x, y);
        if (_map.HasTree(x, y)) _trees.SetCell(cell, 0, TreeTiles.Pick(biome, variant));
        else _trees.EraseCell(cell);
        DrawPlant(x, y);

        Deposit deposit = _map.GetDeposit(new TilePos(x, y));
        if (deposit != Deposit.None) _deposits.SetCell(cell, (int)deposit, Sprites.PickDepositTile(deposit, variant));
        else _deposits.EraseCell(cell);
    }

    /// <summary>Plants grow where nothing else stands and where nobody walks all the time.</summary>
    private void DrawPlant(int x, int y)
    {
        var tile = new TilePos(x, y);
        bool isFree = !_map.HasTree(x, y) && _map.GetDeposit(tile) == Deposit.None && !_occupied.Contains(tile) && (_worn.Length == 0 || _worn[y * _map.Width + x] == 0);
        Plant? plant = isFree ? PlantTiles.Pick(_map.GetTerrain(x, y), _map.GetBiome(tile), IsByWater(x, y), Variant(y + 9, x + 5) % 10_000) : null;
        if (plant is { } kind) _plants.SetCell(new Vector2I(x, y), 0, PlantTiles.Find(kind, _map.GetBiome(tile)));
        else _plants.EraseCell(new Vector2I(x, y));
    }

    /// <summary>Whether water and land meet here.</summary>
    private bool IsByWater(int x, int y)
    {
        bool isWater = _map.GetTerrain(x, y) <= Terrain.ShallowWater;
        (int X, int Y)[] sides = [(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)];
        return sides.Any(s => _map.Contains(s.X, s.Y) && _map.GetTerrain(s.X, s.Y) <= Terrain.ShallowWater != isWater);
    }

    /// <summary>Draws the trails anew when something was built, demolished or abandoned.</summary>
    private void ShowTrails(GameState game)
    {
        int state = game.Map.Structures.Aggregate(17, (sum, s) => HashCode.Combine(sum, s.Id, s.IsBuilt));
        state = game.Neighbors.Aggregate(state, (sum, n) => HashCode.Combine(sum, n.Id, n.InhabitedHouses, n.Houses.Count()));
        TilePos[] camps = game.Campaigns.Where(c => c.State == CampaignState.Camping).Select(c => c.CampSite).ToArray();
        state = camps.Aggregate(HashCode.Combine(state, game.Camp?.Position), HashCode.Combine);
        if (state == _trailState) return;
        _trailState = state;

        byte[] before = _worn;
        HashSet<TilePos> occupiedBefore = _occupied;
        _worn = Trails.Draw(game);
        _occupied = game.Map.Structures.SelectMany(s => s.Tiles).Concat(game.Neighbors.SelectMany(n => n.Houses.Append(n.Center)).SelectMany(Footprint)).ToHashSet();
        // A fire on the road is as large as the one in the village, but stands in the middle of its tile.
        foreach (TilePos camp in camps) _occupied.UnionWith(Footprint(new TilePos(camp.X - 1, camp.Y - 1)).Concat(Footprint(camp)));
        if (game.Camp is { } bandits) _occupied.UnionWith(Footprint(bandits.Position));
        _ground.SetTrails(_worn);
        for (int i = 0; i < _worn.Length; i++)
        {
            if (_worn[i] != (before.Length == 0 ? 0 : before[i])) DrawPlant(i % _map.Width, i / _map.Width);
        }
        foreach (TilePos tile in _occupied.Union(occupiedBefore).Where(t => _occupied.Contains(t) != occupiedBefore.Contains(t))) DrawPlant(tile.X, tile.Y);
    }

    private static IEnumerable<TilePos> Footprint(TilePos corner) =>
        Enumerable.Range(0, Structure.Size * Structure.Size).Select(i => new TilePos(corner.X + i % Structure.Size, corner.Y + i / Structure.Size));

    private void DrawCrops(Structure structure, Season season)
    {
        for (int i = 0; i < structure.FieldTiles.Count; i++)
        {
            var cell = new Vector2I(structure.FieldTiles[i].X, structure.FieldTiles[i].Y);
            int stage = structure.GetField(i) switch
            {
                FieldState.Fallow => -1,
                FieldState.Ripe => 2,
                _ => season == Season.Spring ? 0 : 1,
            };
            if (_crops.GetCellAtlasCoords(cell).X == stage) continue;
            if (stage < 0) _crops.EraseCell(cell);
            else _crops.SetCell(cell, 0, new Vector2I(stage, 0));
        }
    }

    private static int Variant(int x, int y) => unchecked((int)(((uint)x * 73856093u ^ (uint)y * 19349663u) >> 7) & 0xFFFF);
}
