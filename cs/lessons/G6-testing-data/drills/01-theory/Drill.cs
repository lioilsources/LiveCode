// DRILL 01 — [Theory]: table-driven test v xUnit (≈ []struct + t.Run, pytest.mark.parametrize)
//
// Tentokrát kód NEPÍŠEŠ, píšeš TESTY. Funkce `AgeParser.Parse(string raw)` je daná
// (leží dole v DrillTests.cs). Specifikace:
//   - vrátí věk 0..150, okrajové mezery nevadí ("  42 " → 42)
//   - text, který není celé číslo → FormatException
//   - číslo mimo 0..150 → ArgumentOutOfRangeException
//
// Napiš:
//
//   public class AgeParserTests
//   {
//       [Theory] + aspoň 3× [InlineData("…", očekávaný věk)]; mezi řádky obě hranice 0 a 150
//       public void Parse_ValidInput_ReturnsAge(string raw, int expected)
//
//       public static TheoryData<string> NotNumbers => …            aspoň 3 řádky
//
//       [Theory] + [MemberData(nameof(NotNumbers))]
//       public void Parse_NotANumber_ThrowsFormatException(string raw)
//
//       [Theory] + [InlineData] aspoň jednou pod 0 a jednou nad 150
//       public void Parse_OutOfRange_ThrowsArgumentOutOfRange(string raw)
//   }
//
// Těla testů: `Assert.Equal(expected, actual)` (expected první!) a `Assert.Throws<T>(() => …)`.
// DrillTests.cs si tvoje tabulky přečte reflexí a ověří, že řádky odpovídají specifikaci;
// tvoje testy pak běží jako každé jiné.
//
// Sval: `[Theory]`, `[InlineData(...)]`, `TheoryData<T>` s `new() { … }`, `[MemberData(nameof(...))]`.
//
//   dotnet test lessons/G6-testing-data/drills/01-theory
