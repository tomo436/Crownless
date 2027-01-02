using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.World;
using Crownless.Sound;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Places buildings, sets what happens in them and demolishes them.</summary>
public sealed class BuildControl(Session session) : IControl
{
    private Structure? SelectedStructure => session.Selection.StructureId is { } id ? session.Game.Map.FindStructure(id) : null;

    public void Connect(Hud hud)
    {
        hud.BuildPanel.KindChosen += ToggleBuilding;
        hud.StructurePanel.PriorityChosen += SetPriority;
        hud.StructurePanel.ProductChosen += SetProduct;
        hud.StructurePanel.DemolishChosen += Demolish;
    }

    public void Build(StructureKind kind, Vector2 worldPosition)
    {
        // The preview may be one frame old, so the place directly under the mouse counts.
        session.BuildPreview.Start(kind);
        session.BuildPreview.Update(session.Game, worldPosition, 0);
        if (session.Game.TryBuild(kind, session.BuildPreview.Tile) != PlacementResult.Ok) return;
        session.Audio.Play(Effect.Place);
        // A wall consists of many pieces, everything else can be repeated with Shift.
        if (kind == StructureKind.Wall || Input.IsKeyPressed(Key.Shift)) session.ShowState();
        else session.Cancel();
    }

    private void ToggleBuilding(StructureKind kind)
    {
        bool isSame = session.BuildPreview.Kind == kind;
        session.Cancel();
        if (isSame) return;
        session.BuildPreview.Start(kind);
        session.ShowState();
    }

    private void SetPriority(WorkPriority priority)
    {
        if (SelectedStructure is { } structure) session.Game.SetPriority(structure, priority);
        session.ShowState();
    }

    private void SetProduct(Resource product)
    {
        if (SelectedStructure is { Product: not null } structure) session.Game.SetProduct(structure, product);
        session.ShowState();
    }

    private void Demolish()
    {
        if (SelectedStructure is { } structure) session.Game.TryDemolish(structure);
        session.ShowState();
    }
}
