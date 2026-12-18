using System.Runtime.InteropServices;

class Result
{
    /// <summary>Vrátí k nejčastějších slov textu (lowercase), seřazených podle četnosti
    /// sestupně a při shodě ordinálně vzestupně.</summary>
    public static List<string> topKWords(string text, int k)
    {
        var cnt = new Dictionary<string, int>();
        // null separátor = libovolný whitespace (mezery, taby, \n); RemoveEmptyEntries = žádné "" tokeny
        foreach (var w in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            CollectionsMarshal.GetValueRefOrAddDefault(cnt, w.ToLowerInvariant(), out _)++;   // ToLower() závisí na kultuře (turecké I)

        return cnt
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)   // bez comparera řadí podle kultury
            .Take(k)                                         // Take za koncem nevadí
            .Select(kv => kv.Key)
            .ToList();
    }
}
