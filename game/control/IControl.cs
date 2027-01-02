namespace Crownless;

/// <summary>Carries out what players choose in one area of the game, such as trade or war.</summary>
public interface IControl
{
    /// <summary>Listens to the displays. Called again whenever they are created anew, for example in another language.</summary>
    void Connect(Hud hud);
}
