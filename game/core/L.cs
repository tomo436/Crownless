using System;
using System.Globalization;
using Godot;

namespace Crownless;

/// <summary>
/// Language of the game. The English texts in the code are the keys, locale/de.po holds the German ones.
/// Texts missing from the translation appear in English.
/// </summary>
public static class L
{
    public const string English = "en";
    public const string German = "de";

    public static string Language => TranslationServer.GetLocale().StartsWith(German) ? German : English;

    private static CultureInfo Culture => CultureInfo.GetCultureInfo(Language == German ? "de-DE" : "en-US");

    public static void Use(string language) => TranslationServer.SetLocale(language == German ? German : English);

    /// <summary>Translates a fixed text.</summary>
    /// <param name="context">Tells apart identical English texts with different translations.</param>
    public static string T(string text, string context = "") => TranslationServer.Translate(text, context);

    /// <summary>Translates a text with inserted values. The key contains {0}, {1} and so on in their place.</summary>
    /// <param name="context">Tells apart identical English texts with different translations.</param>
    public static string F(FormattableString text, string context = "") => string.Format(Culture, T(text.Format, context), text.GetArguments());
}
