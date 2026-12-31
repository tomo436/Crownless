using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Recruiting;

public enum Offer
{
    /// <summary>Simply invite without offering anything.</summary>
    Invitation,
    /// <summary>Respond to the wish. If the village cannot fulfil it yet, it becomes a promise.</summary>
    Wish,
}

public enum OfferResult
{
    Accepted,
    Declined,
    /// <summary>Has heard enough and moves on.</summary>
    Left,
}

/// <summary>Rules for the conversation between leader and stranger. All numbers are starting values open to balancing.</summary>
internal static class Persuasion
{
    private const int BaseChance = 20;
    private const int ChancePerCharisma = 3;
    private const float ChancePerReputation = 0.5f;
    private const int MetWishBonus = 35;
    private const int PromiseBonus = 20;
    private const int MealBonus = 10;
    private const int HomelessBonus = 10;
    private const int WinterBonus = 10;
    private const int GreedyMalus = 10;
    private const int FailedOfferMalus = 15;
    private const int MinChance = 5;
    private const int MaxChance = 95;

    private const float MealReputation = 1f;
    private const float WelcomeContentment = 60f;

    /// <returns>Chance of success in percent.</returns>
    public static int GetChance(GameState game, Stranger stranger, Offer offer)
    {
        // Hardly anyone moves to a village where everyone is freezing.
        if (!game.FireBurns) return MinChance;

        int chance = BaseChance
            + ChancePerCharisma * (game.Leader?.Charisma ?? 0)
            + (int)((game.Reputation - GameState.StartingReputation) * ChancePerReputation)
            - FailedOfferMalus * stranger.FailedOffers;
        if (offer == Offer.Wish) chance += IsWishMet(game, stranger) ? MetWishBonus : PromiseBonus;
        if (stranger.HasEaten) chance += MealBonus;
        if (stranger.Kind != StrangerKind.Wanderer) chance += HomelessBonus;
        if (game.Date.Season == Season.Winter) chance += WinterBonus;
        if (stranger.Person.Traits.Contains(Trait.Greedy)) chance -= GreedyMalus;
        return Math.Clamp(chance, MinChance, MaxChance);
    }

    /// <summary>Already counts the stranger, because there has to be room for them.</summary>
    public static bool IsWishMet(GameState game, Stranger stranger) =>
        Wishes.IsMet(game, stranger.Wish, game.Villagers + 1);

    public static bool TryShareMeal(GameState game, Stranger stranger)
    {
        if (stranger.HasEaten || !game.Stock.TryTakeMeal()) return false;
        stranger.HasEaten = true;
        stranger.Person.Satiety = Needs.Clamp(stranger.Person.Satiety + Needs.MealValue);
        game.ChangeReputation(MealReputation);
        return true;
    }

    public static OfferResult MakeOffer(GameState game, Stranger stranger, Offer offer)
    {
        if (game.Random.Next(100) < GetChance(game, stranger, offer))
        {
            // Check before they move in, afterwards the newcomer already counts as a resident.
            bool isPromise = offer == Offer.Wish && !IsWishMet(game, stranger);
            game.RemoveStranger(stranger);
            game.AddResident(stranger.Person);
            stranger.Person.Contentment = WelcomeContentment;
            game.Chronicle.Recruited++;
            if (isPromise) game.OpenPromises.Add(new Promise(stranger.Id, stranger.Wish, Promises.GetDueTick(game.Date)));
            else if (offer == Offer.Wish) Wishes.Pay(game, stranger.Wish);
            game.EndTalk();
            return OfferResult.Accepted;
        }

        stranger.FailedOffers++;
        if (stranger.IsOpenToTalk) return OfferResult.Declined;
        game.EndTalk();
        StrangerBehavior.Leave(game, stranger);
        return OfferResult.Left;
    }
}
