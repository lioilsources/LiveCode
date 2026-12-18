class Result
{
    /// <summary>Sloučí překrývající se nebo dotýkající se uzavřené intervaly [start, end]
    /// a vrátí výsledek seřazený podle začátku. Vstup nemění (ani pořadí, ani vnitřní listy).</summary>
    public static List<List<int>> mergeIntervals(List<List<int>> intervals)
    {
        var sorted = intervals.ToList();                       // kopie: Sort řadí na místě
        sorted.Sort((a, b) => a[0].CompareTo(b[0]));           // NE a[0] - b[0]: 10^9 - (-10^9) přeteče

        var merged = new List<List<int>>();
        foreach (var iv in sorted)
        {
            if (merged.Count > 0 && iv[0] <= merged[^1][1])    // `<=`: dotýkající se intervaly se slučují
                merged[^1][1] = Math.Max(merged[^1][1], iv[1]); // Max: vnořený interval nesmí end zmenšit
            else
                merged.Add([iv[0], iv[1]]);                    // NOVÝ vnitřní list, ne ten volajícího (aliasing)
        }
        return merged;
    }
}
