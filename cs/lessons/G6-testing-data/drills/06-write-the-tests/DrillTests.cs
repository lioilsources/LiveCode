using System.Text.RegularExpressions;

public static class Slugs
{
    private static string NonEmpty(string slug) =>
        slug.Length > 0 ? slug : throw new ArgumentException("nothing left to slugify");

    // --- dvě správné implementace: kontrola nesmí záviset na tom, JAK je funkce napsaná ---

    public static string ViaRegex(string text) =>
        NonEmpty(Regex.Replace(text.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'));

    public static string ViaLoop(string text)
    {
        var words = new List<string>();
        var word = "";
        foreach (var ch in text.ToLowerInvariant())
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                word += ch;
            }
            else if (word.Length > 0)
            {
                words.Add(word);
                word = "";
            }
        }
        if (word.Length > 0) words.Add(word);
        return NonEmpty(string.Join('-', words));
    }

    // --- rozbité implementace: každá porušuje právě jedno pravidlo ------------------------

    public static readonly Dictionary<string, (Func<string, string> Slugify, string Hint)> Mutants = new()
    {
        ["KeepsCase"] = (t => NonEmpty(Regex.Replace(t, "[^a-zA-Z0-9]+", "-").Trim('-')),
            "pravidlo 1: neověřuješ, že výsledek je malými písmeny"),
        ["OneDashPerCharacter"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9]", "-").Trim('-')),
            "pravidlo 2: zkus víc oddělovačů za sebou, třeba \"a  -  b\""),
        ["KeepsUnderscore"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9_]+", "-").Trim('-')),
            "pravidlo 2: podtržítko je taky oddělovač (\"snake_case\")"),
        ["KeepsAccentedLetters"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), @"[\W_]+", "-").Trim('-')),
            "pravidlo 2: písmeno s diakritikou je oddělovač (\"café\"); \\w v .NET bere i „é“"),
        ["DropsDigits"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), "[^a-z]+", "-").Trim('-')),
            "pravidlo 2: číslice mají zůstat (\"top 10\")"),
        ["DeletesPunctuation"] = (t => NonEmpty(Regex.Replace(Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9\s]+", ""), @"\s+", "-").Trim('-')),
            "pravidlo 2: interpunkce bez mezer okolo se mění na pomlčku, nemaže se (\"rock&roll\")"),
        ["KeepsLeadingDash"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9]+", "-").TrimEnd('-')),
            "pravidlo 3: zkus vstup, který ZAČÍNÁ oddělovačem"),
        ["KeepsTrailingDash"] = (t => NonEmpty(Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9]+", "-").TrimStart('-')),
            "pravidlo 3: zkus vstup, který KONČÍ oddělovačem"),
        ["NeverThrows"] = (t => Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'),
            "pravidlo 4: neověřuješ ArgumentException pro prázdný vstup"),
        ["ThrowsOnlyForEmptyString"] = (t => t.Length == 0
                ? throw new ArgumentException("empty input")
                : Regex.Replace(t.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'),
            "pravidlo 4: ArgumentException má přijít i pro samé oddělovače (\"!!!\")"),
    };
}

public class DrillTests
{
    public static TheoryData<string> Correct => new() { nameof(Slugs.ViaRegex), nameof(Slugs.ViaLoop) };

    public static TheoryData<string> MutantNames => [.. Slugs.Mutants.Keys];

    [Theory]
    [MemberData(nameof(Correct))]
    public void ACorrectImplementation_Passes(string name)
    {
        Func<string, string> slugify = name == nameof(Slugs.ViaRegex) ? Slugs.ViaRegex : Slugs.ViaLoop;

        SlugChecks.Check(slugify);   // spadlo to tady? Kontrola tvrdí něco, co ve specifikaci není.
    }

    [Theory]
    [MemberData(nameof(MutantNames))]
    public void ABrokenImplementation_IsCaught(string name)
    {
        var (mutant, hint) = Slugs.Mutants[name];

        var caught = Record.Exception(() => SlugChecks.Check(mutant));   // XunitException z Assert.*, cokoli jiného taky

        Assert.True(caught is not null, $"SlugChecks.Check nepoznal rozbitou implementaci `{name}`. {hint}");
    }
}
