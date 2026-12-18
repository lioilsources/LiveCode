// Tvar jako na HackerRanku: `class Result` + public static metoda v camelCase.
// Jméno a parametry neměň — na HackerRanku je volá `Solution.Main`, na který nesaháš.
class Result
{
    /// <summary>Vrátí počet dvojic (a, b) prvků z arr, pro které a - b == k.
    /// Prvky arr jsou navzájem různé, k &gt; 0.</summary>
    public static int countPairs(List<int> arr, int k)
    {
        var seen = new HashSet<long>();          // long: x + k se do int nemusí vejít
        foreach (var x in arr) seen.Add(x);

        int count = 0;
        foreach (var x in arr)
            if (seen.Contains((long)x + k))      // `x + k` v int přeteče a int.MaxValue + 1 „najde" int.MinValue
                count++;
        return count;
    }
}
