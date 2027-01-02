using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class BarracksTests
{
    [Fact]
    public void RecruitTrainsAndThenStandsGuard()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        Resident brave = game.Residents.First(r => !r.IsLeader && r != game.Successor && r.Traits.Contains(Trait.Brave));
        Assert.Equal(RecruitProblem.None, game.Recruit(barracks, SoldierKind.Swordsman));
        Resident recruit = Assert.Single(game.GetSoldiers(barracks));
        Assert.Contains(Trait.Brave, recruit.Traits);
        Assert.NotNull(brave);
        Assert.Equal((3, false, Weapon.None), (game.Stock[Resource.Swords], recruit.IsTrainedSoldier, recruit.Weapon));

        int ticks = 0;
        for (; !recruit.IsTrainedSoldier && ticks < 3000; ticks++) game.Advance();
        Assert.InRange(ticks, Barracks.TrainingTicks, 2 * Barracks.TrainingTicks);
        Assert.Equal(new SoldierTrained(recruit.Name, recruit.IsFemale, SoldierKind.Swordsman), Assert.Single(game.TakeNews().OfType<SoldierTrained>()));

        Advance(game, 200);
        Squad squad = Assert.Single(game.Squads);
        Assert.True(squad.IsProfessional);
        Assert.Equal((squad.Id, Weapon.Sword), (recruit.SquadId, recruit.Weapon));
        Assert.True(barracks.DistanceTo(squad.Position) <= 1);
        Assert.Throws<ArgumentException>(() => game.Dismiss(squad));
    }

    [Fact]
    public void ExplainsWhyNobodyCanBeTrained()
    {
        (GameState game, Structure barracks) = CreateGame(12);
        game.Stock[Resource.Bows] = 0;
        Assert.Equal(RecruitProblem.NoWeapon, game.GetRecruitProblem(barracks, SoldierKind.Archer));
        for (int i = 0; i < 4; i++) Assert.Equal(RecruitProblem.None, game.Recruit(barracks, SoldierKind.Swordsman));
        game.Stock[Resource.Swords] = 5;
        Assert.Equal(RecruitProblem.Full, game.Recruit(barracks, SoldierKind.Swordsman));
        Assert.Equal((5, 4), (game.Stock[Resource.Swords], game.GetSoldiers(barracks).Count()));
        Assert.DoesNotContain(game.GetSoldiers(barracks), s => s == game.Successor || s.IsLeader);

        (game, barracks) = CreateGame(5);
        foreach (Resident resident in game.Residents) resident.IsWounded = true;
        Assert.Equal(RecruitProblem.NoOne, game.Recruit(barracks, SoldierKind.Swordsman));
        barracks.WorkDone = 0;
        Assert.Equal(RecruitProblem.NotBuilt, game.Recruit(barracks, SoldierKind.Swordsman));
    }

    [Fact]
    public void SoldiersNeitherWorkNorAnswerTheAlarm()
    {
        (GameState game, Structure barracks) = CreateGame(10);
        for (int i = 0; i < 3; i++) Player.BuildFinished(game, StructureKind.Woodcutter);
        List<Resident> soldiers = TrainAll(game, barracks, 2, 2);
        Advance(game, 100);
        Assert.All(soldiers, s => Assert.Equal(barracks.Id, s.EmployerId));

        Assert.Equal(game.Residents.Count - 1 - soldiers.Count, game.CallMilitia());
        Assert.Equal(1, game.Squads.Count(s => s.IsProfessional));
        Assert.All(soldiers, s => Assert.True(game.Squads.Single(q => q.Id == s.SquadId).IsProfessional));
        foreach (Squad squad in game.Squads.Where(s => !s.IsProfessional).ToList()) game.Dismiss(squad);
        Assert.Single(game.Squads);
    }

    [Fact]
    public void SoldiersEatTwice()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        float before = Provisions.DaysOfFood(game);
        Resident soldier = TrainAll(game, barracks, 1, 0)[0];
        game.Stock[Resource.Bread] = 400;
        game.Stock[Resource.Meat] = 0;
        Assert.Equal(before * 8 / 9 * 400 / 500, Provisions.DaysOfFood(game), 0.5f);

        foreach (Resident other in game.Residents) other.Satiety = 100;
        soldier.Satiety = 30;
        int food = game.Stock.Food;
        for (int i = 0; i < 200 && soldier.Satiety < 60; i++) game.Advance();
        Assert.Equal((food - 2, true), (game.Stock.Food, soldier.Satiety > 60));
    }

    [Fact]
    public void DischargeAndDemolitionReturnTheWeapon()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        List<Resident> soldiers = TrainAll(game, barracks, 1, 1);
        Assert.Equal((3, 3), (game.Stock[Resource.Swords], game.Stock[Resource.Bows]));
        game.Discharge(soldiers[0]);
        Assert.Equal((4, SoldierKind.None, Weapon.None, 0), (game.Stock[Resource.Swords], soldiers[0].Soldier, soldiers[0].Weapon, soldiers[0].SquadId));

        Assert.True(game.TryDemolish(barracks));
        Assert.Equal(4, game.Stock[Resource.Bows]);
        Assert.All(game.Residents, r => Assert.Equal((SoldierKind.None, 0), (r.Soldier, r.SquadId)));
        Assert.Empty(game.Squads);
    }

    [Fact]
    public void WoundedSoldierReturnsToHisSquad()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        Resident soldier = TrainAll(game, barracks, 2, 0)[0];
        soldier.Health = 45;
        soldier.IsWounded = true;
        SquadBehavior.Lose(game, soldier);
        Assert.Equal((0, Weapon.Sword, barracks.Id), (soldier.SquadId, soldier.Weapon, soldier.EmployerId));
        for (int i = 0; i < 5000 && soldier.SquadId == 0; i++) game.Advance();
        Assert.False(soldier.IsWounded);
        Assert.NotEqual(0, soldier.SquadId);
    }

    [Fact]
    public void SoldierWhoBecomesLeaderLeavesTheService()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        Resident soldier = TrainAll(game, barracks, 1, 0)[0];
        game.NameSuccessor(soldier);
        game.Leader!.Health = 0;
        game.Advance();
        Assert.Same(soldier, game.Leader);
        Assert.Equal((SoldierKind.None, 0, 4), (soldier.Soldier, soldier.SquadId, game.Stock[Resource.Swords]));
    }

    [Fact]
    public void SoldiersFightBetterThanMilitia()
    {
        (int Wounds, int Killed) militia = Fight(professional: false), soldiers = Fight(professional: true);
        Assert.True(soldiers.Wounds < militia.Wounds, $"Soldiers lost {soldiers.Wounds} health, militia {militia.Wounds}");
        Assert.True(soldiers.Killed >= militia.Killed);

        static (int Wounds, int Killed) Fight(bool professional)
        {
            (GameState game, Structure barracks) = CreateGame(6);
            if (professional) TrainAll(game, barracks, 2, 2);
            else game.CallMilitia();
            Squad squad = Assert.Single(game.Squads);
            Assert.Equal(4, game.GetMembers(squad).Count() - (professional ? 0 : 1));
            List<Resident> members = game.GetMembers(squad).ToList();
            foreach (Resident member in members) member.Health = 100;
            for (int i = 0; i < 3; i++) AddWolf(game, 20 + i);
            game.TakeNews();
            game.Attack(squad, game.Animals[0]);
            for (int i = 0; i < 800 && game.Squads.Contains(squad) && squad.Order == SquadOrder.Attack; i++) game.Advance();
            return ((int)members.Sum(m => 100 - m.Health), game.TakeNews().OfType<AnimalKilled>().Count());
        }
    }

    [Fact]
    public void ArchersHitFromAfarAndAreWeakUpClose()
    {
        (GameState game, Structure barracks) = CreateGame(6);
        Resident archer = TrainAll(game, barracks, 0, 1)[0];
        AddWolf(game, 25);
        Animal wolf = game.Animals[0];
        wolf.Tile = archer.Tile with { X = archer.Tile.X + 4 };
        Attack far = Defense.GetAttack(game, archer, wolf);
        wolf.Tile = archer.Tile with { X = archer.Tile.X + 1 };
        Attack close = Defense.GetAttack(game, archer, wolf);
        Assert.True(far.Range > 1 && close.Range == 1 && close.MaxDamage < far.MaxDamage);
    }

    [Fact]
    public void GarrisonSurvivesTheWinterAndBringsItsPreyHome()
    {
        (GameState game, Structure barracks) = CreateGame(8);
        List<Resident> soldiers = TrainAll(game, barracks, 2, 2);
        game.Stock[Resource.Coal] = 500;
        game.Stock[Resource.Bread] = 900;
        soldiers[0].Carrying = new Goods(Resource.Meat, 3);
        int meat = game.Stock[Resource.Meat];
        Advance(game, 300);
        Assert.Equal(meat + 3, game.Stock[Resource.Meat]);
        while (game.Date.Year == 1)
        {
            foreach (Animal animal in game.Animals.ToList()) game.RemoveAnimal(animal);
            game.Advance();
        }
        Assert.Equal(0, game.Chronicle.Deaths);
        Assert.All(soldiers, s => Assert.True(s.IsTrainedSoldier && s.SquadId != 0));
    }

    [Fact]
    public void SoldiersSurviveSaving()
    {
        (GameState game, Structure barracks) = CreateGame(9);
        TrainAll(game, barracks, 1, 1);
        game.Recruit(barracks, SoldierKind.Archer);
        Advance(game, 200);
        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(saved, SaveSerializer.Serialize(loaded));
        Advance(game, 1500);
        Advance(loaded, 1500);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
        Assert.Equal(3, loaded.Residents.Count(r => r.IsTrainedSoldier));

        JsonNode broken = JsonNode.Parse(saved)!;
        foreach (JsonNode? resident in broken["Village"]!["Residents"]!.AsArray()) resident!["EmployerId"] = null;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(broken.ToJsonString()));
    }

    private static List<Resident> TrainAll(GameState game, Structure barracks, int swordsmen, int archers)
    {
        for (int i = 0; i < swordsmen; i++) Assert.Equal(RecruitProblem.None, game.Recruit(barracks, SoldierKind.Swordsman));
        for (int i = 0; i < archers; i++) Assert.Equal(RecruitProblem.None, game.Recruit(barracks, SoldierKind.Archer));
        List<Resident> soldiers = game.GetSoldiers(barracks).OrderBy(s => s.Soldier).ToList();
        foreach (Resident soldier in soldiers.Where(s => !s.IsTrainedSoldier))
        {
            soldier.Training = Barracks.TrainingTicks - Barracks.DrillTicks;
            Barracks.CompleteDrill(game, soldier);
        }
        Barracks.Update(game);
        return soldiers;
    }

    /// <summary>A village in world 42 with barracks, four of each weapon and open land in the east.</summary>
    private static (GameState Game, Structure Barracks) CreateGame(int residents)
    {
        GameState game = TestWorld.NewGameWithPlain();
        while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.NameSuccessor(game.Residents.First(r => !r.IsLeader));
        game.Stock[Resource.Stone] = 50;
        game.Stock[Resource.Swords] = 4;
        game.Stock[Resource.Bows] = 4;
        game.Stock[Resource.Bread] = 500;
        return (game, Player.BuildFinished(game, StructureKind.Barracks));
    }

    private static void AddWolf(GameState game, int x)
    {
        TilePos tile = game.Map.Start with { X = game.Map.Start.X + x };
        game.AddAnimal(new Animal(AnimalKind.Wolf) { Id = game.NextAnimalId++, Tile = tile, Home = tile, LeavesTick = 100_000 });
    }

    private static void Advance(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }
}
