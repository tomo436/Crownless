using Crownless.Simulation.Economy;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>Why no settlers can set out right now, or why a place is unsuitable.</summary>
public enum SettleProblem
{
    None,
    /// <summary>Water, rock, deposits or buildings leave no room for enough houses.</summary>
    NoRoom,
    TooCloseToHome,
    TooCloseToVillage,
    /// <summary>The world has as many villages as it can feed.</summary>
    TooManyVillages,
    /// <summary>Someone lives there again or is on the way to it.</summary>
    Taken,
    /// <summary>Another group of yours has not arrived yet.</summary>
    AlreadyOnTheRoad,
    Winter,
    /// <summary>They would have too little time to prepare for winter.</summary>
    TooLate,
    TooFewPeople,
    NotEnoughFood,
    NotEnoughWood,
    NotEnoughCoal,
    Unreachable,
}

/// <summary>Where settlers go and how they get there.</summary>
/// <param name="Center">Top left tile of the future village fire.</param>
/// <param name="Plots">Building plots, the nearest first.</param>
/// <param name="RuinId">The abandoned village they resettle, or 0 for a new one.</param>
/// <param name="Days">Length of the journey.</param>
public sealed record SettlementPlan(TilePos Center, IReadOnlyList<TilePos> Plots, int RuinId, IReadOnlyList<TilePos> Route, int Days);

/// <summary>People on the way to found a village or to resettle an abandoned one. They never turn back.</summary>
public sealed class Settlers : Column
{
    public const int MinCount = 8;
    public const int MaxCount = 15;

    /// <summary>The village they come from, or 0 for yours.</summary>
    public required int HomeId { get; init; }

    public required int Count { get; init; }

    public override int Size => Count;

    /// <summary>Top left tile of the future village fire.</summary>
    public required TilePos Center { get; init; }

    public required IReadOnlyList<TilePos> Plots { get; init; }

    /// <summary>The abandoned village they resettle, or 0 for a new one.</summary>
    public required int RuinId { get; init; }

    public bool AreYours => HomeId == 0;

    /// <summary>What the new village starts with.</summary>
    public Stock Supplies { get; } = new();

    /// <summary>Nobody else can build here any more.</summary>
    internal bool Contains(TilePos tile) => Math.Max(Math.Abs(tile.X - Center.X), Math.Abs(tile.Y - Center.Y)) <= Neighbor.Radius + 1;
}
