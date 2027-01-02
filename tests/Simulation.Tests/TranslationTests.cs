using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Compares the texts in the code with locale/de.po. The game itself is not needed for this.</summary>
public partial class TranslationTests
{
    private static readonly string Root = FindRoot();

    [Fact]
    public void EveryTextIsTranslated()
    {
        string[] missing = [.. TextsInCode().Except(ReadTranslation().Select(t => (t.Context, t.Id))).Select(t => $"{t.Context}|{t.Id}")];

        Assert.True(missing.Length == 0, string.Join("\n", missing));
    }

    [Fact]
    public void NoTranslationIsLeftOver()
    {
        string[] unused = [.. ReadTranslation().Select(t => (t.Context, t.Id)).Except(TextsInCode()).Select(t => $"{t.Context}|{t.Id}")];

        Assert.True(unused.Length == 0, string.Join("\n", unused));
    }

    [Fact]
    public void TranslationsKeepAllInsertedValues()
    {
        Assert.All(ReadTranslation(), t =>
        {
            Assert.NotEmpty(t.Text);
            Assert.Equal(Values(t.Id), Values(t.Text));
        });

        static string[] Values(string text) => [.. ValuePattern().Matches(text).Select(m => m.Value).Distinct().Order()];
    }

    [Fact]
    public void EveryTranslationExistsOnce() => Assert.Equal(ReadTranslation().Count, ReadTranslation().DistinctBy(t => (t.Context, t.Id)).Count());

    /// <summary>All calls of L.T and L.F in the game, plus the messages about broken save games that the game shows.</summary>
    private static HashSet<(string Context, string Id)> TextsInCode()
    {
        var texts = new HashSet<(string, string)>();
        foreach (string file in Directory.GetFiles(Path.Combine(Root, "game"), "*.cs", SearchOption.AllDirectories))
        {
            string code = File.ReadAllText(file);
            foreach (Match call in CallPattern().Matches(code))
            {
                int position = call.Index + call.Length;
                string id = ReadText(code, ref position, isInterpolated: call.Groups[1].Value == "F");
                Match context = ContextPattern().Match(code, position);
                texts.Add((context.Success ? context.Groups[1].Value : "", id));
            }
        }
        string serializer = File.ReadAllText(Path.Combine(Root, "src", "Simulation", "Saving", "SaveSerializer.cs"));
        foreach (Match message in SaveMessagePattern().Matches(serializer)) texts.Add(("", message.Groups[1].Value));
        return texts;
    }

    /// <summary>Reads a string up to its closing quote. Inserted values become {0}, {1} and so on, but keep their format.</summary>
    private static string ReadText(string code, ref int position, bool isInterpolated)
    {
        var text = new StringBuilder();
        int values = 0;
        while (code[position] != '"')
        {
            if (isInterpolated && code[position] == '{') text.Append('{').Append(values++).Append(SkipValue(code, ref position)).Append('}');
            else
            {
                if (code[position] == '\\') text.Append(code[position++]);
                text.Append(code[position++]);
            }
        }
        position++;
        return text.ToString();
    }

    /// <summary>Skips an inserted value including all strings inside it and returns its format, such as ":P0".</summary>
    private static string SkipValue(string code, ref int position)
    {
        int depth = 0;
        int format = -1;
        for (position++; depth > 0 || code[position] != '}'; position++)
        {
            char c = code[position];
            if (c == '"')
            {
                bool isInterpolated = code[position - 1] == '$';
                position++;
                ReadText(code, ref position, isInterpolated);
                position--;
            }
            else if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == ':' && depth == 0) format = position;
        }
        string result = format < 0 ? "" : code[format..position];
        position++;
        return result;
    }

    private static List<(string Context, string Id, string Text)> ReadTranslation()
    {
        var entries = new List<(string, string, string)>();
        foreach (string block in File.ReadAllText(Path.Combine(Root, "locale", "de.po")).ReplaceLineEndings("\n").Split("\n\n"))
        {
            string id = Read(block, "msgid");
            // The first entry describes the file.
            if (id.Length > 0) entries.Add((Read(block, "msgctxt"), id, Read(block, "msgstr")));
        }
        return entries;

        static string Read(string block, string keyword)
        {
            Match match = Regex.Match(block, $"^{keyword} ((?:\".*\"\n?)+)", RegexOptions.Multiline);
            return string.Concat(match.Groups[1].Value.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line[1..^1]));
        }
    }

    private static string FindRoot([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));

    [GeneratedRegex("""\bL\.([TF])\(\$?"(?=[^"])""")]
    private static partial Regex CallPattern();

    [GeneratedRegex("""\G, "([^"]*)"\)""")]
    private static partial Regex ContextPattern();

    [GeneratedRegex(@"""([A-Z][^""\\\r\n]*save game[^""\\\r\n]*\.)""")]
    private static partial Regex SaveMessagePattern();

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex ValuePattern();
}
