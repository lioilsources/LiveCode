using System.Text;

class Result
{
    /// <summary>Vrátí délku (v Unicode znacích = code pointech) nejdelšího podřetězce s
    /// bez opakujících se znaků.</summary>
    public static int longestUniqueSubstring(string s)
    {
        var last = new Dictionary<Rune, int>();   // znak → index (v runách) posledního výskytu
        int best = 0, left = 0, right = 0;        // left jde jen doprava
        foreach (var ch in s.EnumerateRunes())    // po code pointech; `foreach (char …)` by rozbil emoji na 2 půlky
        {
            if (last.TryGetValue(ch, out var prev) && prev >= left)   // `>= left`: výskyt před oknem nepočítej ("abba")
                left = prev + 1;
            last[ch] = right;
            best = Math.Max(best, right - left + 1);
            right++;
        }
        return best;
    }
}
