using System;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>The ground of the whole world in a single rectangle. The shader draws it from a map with one pixel per tile.</summary>
public partial class Ground : Node2D
{
    private static readonly Texture2D[] Textures = GroundTiles.CreateTextures();

    private readonly SeasonMaterial _season = new("terrain/ground", Textures);
    private readonly WorldMap _map;
    private readonly byte[] _rows;
    private readonly ImageTexture _tiles, _trails;
    private bool _isChanged;

    public Ground(WorldMap map)
    {
        _map = map;
        _rows = new byte[map.Width * map.Height];
        _tiles = ImageTexture.CreateFromImage(ToImage(_rows));
        _trails = ImageTexture.CreateFromImage(ToImage(new byte[_rows.Length]));
        Material = _season.Material;
        _season.Material.SetShaderParameter("tiles", _tiles);
        _season.Material.SetShaderParameter("trails", _trails);
        _season.Material.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        _season.Material.SetShaderParameter("terrain_count", GroundTiles.TerrainCount);
        _season.Material.SetShaderParameter("variants", GroundTiles.Variants);
    }

    // Godot needs a constructor without parameters.
    private Ground() : this(new WorldMap(1, 1, 0)) { }

    public override void _Draw() => DrawRect(new Rect2(0, 0, _map.Width * WorldView.TileSize, _map.Height * WorldView.TileSize), Colors.White);

    public void SetTile(int x, int y)
    {
        _rows[y * _map.Width + x] = (byte)GroundTiles.GetRow(_map.GetTerrain(x, y), _map.GetBiome(new TilePos(x, y)));
        _isChanged = true;
    }

    public void SetTrails(byte[] worn) => _trails.Update(ToImage(worn));

    public void Show(GameDate date)
    {
        _season.Show(date);
        if (!_isChanged) return;
        _isChanged = false;
        _tiles.Update(ToImage(_rows));
    }

    private Image ToImage(byte[] values) => Image.CreateFromData(_map.Width, _map.Height, false, Image.Format.R8, values);
}
