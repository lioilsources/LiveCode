// DRILL 01 — čtení vstupu ve formátu HackerRanku (≈ bufio.Scanner + ScanWords)
//
// Napiš:
//
//   public static class Input
//   {
//       public static List<int> ReadInts(TextReader reader)
//   }
//
// Vstup: první token je n, následuje n celých čísel oddělených libovolným
// whitespace (mezery, \n, \r\n, víc mezer za sebou — nezáleží na rozložení do řádků).
// Vrať přesně těch n čísel; co je ve vstupu za nimi, tě nezajímá.
// Pro n = 0 vrať prázdný list.
// Chyba = FormatException: prázdný vstup, méně než n čísel, nebo token není číslo.
//
// Sval: `var t = reader.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);`
// (null separátor = libovolný whitespace, RemoveEmptyEntries = žádné prázdné tokeny)
// a index `k`, který jde dopředu: `int.Parse(t[k++])`. int.Parse("x") hodí
// FormatException sám; prázdný a krátký vstup ohlídej ty (jinak IndexOutOfRangeException).
//
// 🧨 HackerRank stub dělá `ReadLine().TrimEnd().Split(' ')` — na dvou mezerách
// za sebou dostaneš prázdný token a int.Parse("") hodí FormatException.
// 🧨 `tokens.RemoveAt(0)` jako náhrada Go `next()` je O(n) na token, celé O(n²):
// test má 3·10^5 čísel a nedoběhne.
//
//   dotnet test hackerrank/drills/01-read-ints
