using System.Text;

// Režim „celý program": žádný stub, čteš stdin a píšeš stdout sám.
//
// Čti přes Console.In a piš přes Console.Out — test je podstrčí přes Console.SetIn/SetOut.
// (Console.OpenStandardInput()/OpenStandardOutput() jdou mimo ně: v testu by četly
// skutečný stdin test hostu a mohly by viset.)
class Solution
{
    public static void Main(string[] args)
    {
        // celý vstup naráz, tokeny přes libovolný whitespace (≈ bufio.Scanner + ScanWords); \r\n nevadí
        var t = Console.In.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int k = 0;                                    // index dalšího tokenu (≈ Go closure next())

        int n = int.Parse(t[k++]);
        var pre = new long[n + 1];                    // long: součty jdou až k 2·10^14, int tiše přeteče
        for (int i = 0; i < n; i++) pre[i + 1] = pre[i] + int.Parse(t[k++]);

        int q = int.Parse(t[k++]);
        var sb = new StringBuilder();
        for (int i = 0; i < q; i++)
        {
            int l = int.Parse(t[k++]), r = int.Parse(t[k++]);
            sb.Append(pre[r] - pre[l - 1]).Append('\n');   // 1-based [l, r] = pre[r] - pre[l - 1]
        }
        Console.Out.Write(sb);                        // JEDEN zápis; Console.WriteLine v cyklu flushne každý řádek
        Console.Out.Flush();
    }
}
