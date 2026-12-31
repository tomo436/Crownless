using System.Collections.Generic;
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

    private static readonly Texture2D[] GroundTextures = PlaceholderTiles.CreateGroundTextures();
    private static readonly Texture2D[] TreeTextures = PlaceholderTiles.CreateTreeTextures();

    private readonly WorldMap _map;
    private readonly SeasonMaterial _groundMaterial = new(GroundTextures);
    private readonly SeasonMaterial _treeMaterial = new(TreeTextures);
    private readonly TileMapLayer _ground, _crops, _deposits, _trees;
    private readonly StructureLayer _structures = new();
    private readonly PeopleLayer _people = new();
    private readonly EnemyLayer _enemies = new();
    private readonly CampLayer _camp = new();
    private readonly CampaignLayer _campaigns = new();
    private readonly NeighborLayer _neighbors = new();
    private readonly ColumnLayer _columns = new();
    private readonly ArrowLayer _arrows = new();

    public WorldView(WorldMap map)
    {
        _map = map;
        _ground = new TileMapLayer
        {
            TileSet = PlaceholderTiles.CreateGroundTileSet(GroundTextures[0]),
            Material = _groundMaterial.Material,
            ZIndex = -1,
        };
        _crops = new TileMapLayer { TileSet = PlaceholderTiles.CreateCropTileSet(), ZIndex = -1 };
        _deposits = new TileMapLayer { TileSet = Sprites.CreateDepositTileSet(), ZIndex = -1 };
        _trees = new TileMapLayer
        {
            TileSet = PlaceholderTiles.CreateTreeTileSet(TreeTextures[0]),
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

        var objects = new Node2D { YSortEnabled = true };
        AddChild(_ground);
        AddChild(_crops);
        AddChild(_deposits);
        AddChild(objects);
        objects.AddChild(_trees);
        objects.AddChild(_structures);
        objects.AddChild(_people);
        objects.AddChild(_enemies);
        objects.AddChild(_camp);
        objects.AddChild(_campaigns);
        objects.AddChild(_neighbors);
        objects.AddChild(_columns);
        AddChild(_arrows);
    }

    /// <summary>Shows everything that changes at most once per tick.</summary>
    public void ShowState(GameState game, int? selectedStructureId, bool isCampSelected, int? neighborId)
    {
        _groundMaterial.Show(game.Date);
        _treeMaterial.Show(game.Date);
        foreach (TilePos tile in _map.TakeChangedTiles())
        {
            DrawTile(tile.X, tile.Y);
            _crops.EraseCell(new Vector2I(tile.X, tile.Y));
        }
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
        _ground.SetCell(cell, 0, PlaceholderTiles.PickGround(_map.GetTerrain(x, y), biome, variant));
        if (_map.HasTree(x, y)) _trees.SetCell(cell, 0, PlaceholderTiles.PickTree(biome, variant));
        else _trees.EraseCell(cell);

        Deposit deposit = _map.GetDeposit(new TilePos(x, y));
        if (deposit != Deposit.None) _deposits.SetCell(cell, (int)deposit, Sprites.PickDepositTile(deposit, variant));
        else _deposits.EraseCell(cell);
    }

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
