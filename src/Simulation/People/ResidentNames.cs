namespace Crownless.Simulation.People;

internal static class ResidentNames
{
    private static readonly string[] MaleNames =
    [
        "Albrecht", "Anselm", "Arnulf", "Balduin", "Bernhard", "Berthold", "Burkhard", "Dietmar", "Dietrich", "Eberhard",
        "Eckbert", "Egon", "Emmerich", "Falk", "Friedrich", "Gebhard", "Gerald", "Gernot", "Gottfried", "Gunther",
        "Hartmut", "Heinrich", "Helmbrecht", "Hermann", "Hugo", "Ingolf", "Konrad", "Kuno", "Lambert", "Leopold",
        "Lothar", "Ludolf", "Manfred", "Markward", "Meinhard", "Norbert", "Ortwin", "Otto", "Raimund", "Reinhard",
        "Richard", "Roland", "Rudolf", "Ruprecht", "Siegfried", "Tankred", "Ulrich", "Volker", "Walther", "Wendelin",
        "Wernher", "Wolfram",
    ];

    private static readonly string[] FemaleNames =
    [
        "Adelheid", "Agnes", "Beatrix", "Berta", "Brunhild", "Christina", "Dietlind", "Edeltraud", "Elisabeth", "Elsbeth",
        "Erika", "Frieda", "Gerlinde", "Gertrud", "Gisela", "Gudrun", "Hedwig", "Heilwig", "Helga", "Hildegard",
        "Ida", "Imma", "Irmgard", "Isolde", "Jutta", "Katharina", "Kunigunde", "Liutgard", "Margarete", "Mathilde",
        "Mechthild", "Oda", "Ottilie", "Richenza", "Roswitha", "Sieglinde", "Sophia", "Theodora", "Uta", "Walburga",
        "Waltraud", "Wiltrud",
    ];

    /// <summary>Chooses a name nobody carries yet. If all are taken, a number is added.</summary>
    public static string Pick(GameRandom random, bool isFemale, IEnumerable<Resident> residents)
    {
        string[] names = isFemale ? FemaleNames : MaleNames;
        HashSet<string> taken = residents.Select(r => r.Name).ToHashSet();
        int first = random.Next(names.Length);
        for (int round = 1; ; round++)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[(first + i) % names.Length] + (round == 1 ? "" : $" {round}.");
                if (!taken.Contains(name)) return name;
            }
        }
    }
}
