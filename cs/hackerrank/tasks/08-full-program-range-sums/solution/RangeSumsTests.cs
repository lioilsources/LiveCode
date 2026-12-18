using System.Diagnostics;
using System.Text;

public class RangeSumsTests
{
    /// <summary>Spustí Solution.Main se vstupem `input` a vrátí, co vypsal na Console.Out.</summary>
    private static string Run(string input, StringWriter? output = null)
    {
        output ??= new StringWriter();
        var savedIn = Console.In;
        var savedOut = Console.Out;
        try
        {
            Console.SetIn(new StringReader(input));
            Console.SetOut(output);
            Solution.Main([]);
        }
        finally
        {
            Console.SetIn(savedIn);
            Console.SetOut(savedOut);
        }
        return output.ToString();
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Sample() =>
        Assert.Equal(["15", "5", "4"], Lines(Run("5\n1 2 3 4 5\n3\n1 5\n2 3\n4 4\n")));

    [Fact]
    public void WindowsLineEndingsAndNegatives() =>
        Assert.Equal(["0", "-5"], Lines(Run("3\r\n-5 10 -5\r\n2\r\n1 3\r\n1 1\r\n")));

    [Fact]
    public void ExtraSpacesBetweenNumbers() =>
        // HackerRank vstupy bývají čisté, ale `Split(' ')` na dvou mezerách dá "" a int.Parse("") spadne
        Assert.Equal(["6"], Lines(Run("3\n1  2   3\n1\n1 3\n")));

    /// <summary>Počítá volání Write*: `Console.WriteLine` v cyklu je aspoň jedno na řádek,
    /// jeden zápis StringBuilderu je jedno.</summary>
    private sealed class CountingWriter : StringWriter
    {
        public int Calls { get; private set; }

        public override void Write(char value) { Calls++; base.Write(value); }
        public override void Write(string? value) { Calls++; base.Write(value); }
        public override void Write(char[] buffer, int index, int count) { Calls++; base.Write(buffer, index, count); }
        public override void Write(ReadOnlySpan<char> buffer) { Calls++; base.Write(buffer); }
        public override void Write(StringBuilder? value) { Calls++; base.Write(value); }
        public override void WriteLine(string? value) { Calls++; base.WriteLine(value); }
        public override void WriteLine(ReadOnlySpan<char> buffer) { Calls++; base.WriteLine(buffer); }
        public override void WriteLine(StringBuilder? value) { Calls++; base.WriteLine(value); }
    }

    [Fact]
    public void LargeInputIsFastAndWrittenAtOnce()
    {
        const int n = 200_000, queries = 200_000;
        var input = new StringBuilder();
        input.Append(n).Append('\n');
        input.AppendJoin(' ', Enumerable.Repeat("1000000000", n)).Append('\n');
        input.Append(queries).Append('\n');
        var want = new string[queries];
        for (int i = 0; i < queries; i++)
        {
            int left = i % 1000 + 1, right = n - i % 777;
            input.Append(left).Append(' ').Append(right).Append('\n');
            want[i] = ((right - left + 1) * 1_000_000_000L).ToString();   // až 2·10^14: int prefix by přetekl
        }
        var output = new CountingWriter();

        var sw = Stopwatch.StartNew();
        var got = Run(input.ToString(), output);
        sw.Stop();

        Assert.Equal(want, Lines(got));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"2·10^5 čísel + 2·10^5 dotazů trvalo {sw.Elapsed.TotalSeconds:F1} s — sčítáš každý dotaz znovu?");
        Assert.True(output.Calls <= queries / 100,
            $"výstup zapsán {output.Calls} voláními Write — posbírej řádky do StringBuilderu a zapiš je " +
            "jedním `Console.Out.Write(sb)`");
    }
}
