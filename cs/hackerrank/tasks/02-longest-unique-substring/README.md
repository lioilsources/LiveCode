# Task 02 — Longest substring without repeating characters

**Časový limit: 15 minut** · HackerRank *Medium* · vzor: sliding window (proměnná šířka) ·
[Go verze](../../../../hackerrank/tasks/02-longest-unique-substring/README.md)

## Zadání

Given a string `s`, return the length of the longest substring that contains
no repeating characters. A character is a Unicode code point.

```csharp
public static int longestUniqueSubstring(string s)
```

### Constraints

- `0 ≤ |s| ≤ 10^6`
- `s` may contain any Unicode characters

### Sample Input

```
abcabcbb
```

### Sample Output

```
3
```

### Explanation

The answer is `"abc"`, with length 3. Note that `"bca"` and `"cab"` also qualify.

## Na co si dát pozor

- 🧨 **`char` není znak.** C# `string` je UTF-16 a `char` je 16bitová *code
  unit*. Čeština (`č`) se vejde do jednoho `char`, emoji a znaky mimo BMP
  zaberou **dva** (surrogate pair): `"a😀".Length == 3`. Dvě různá emoji
  navíc sdílí první půlku, takže `foreach (char ch in s)` v nich najde
  „opakování", které tam není. Je to přesně past z TS (`length` emoji je 2).
  Go má `[]rune`, C# má `Rune`: `foreach (var r in s.EnumerateRunes())`.
  `Rune` je struct s rovností, jde rovnou jako klíč `Dictionary<Rune, int>`.
- Okno proměnné šířky: pravý okraj jde vždy dopředu, levý skáče jen doprava —
  na index za poslední výskyt opakovaného znaku. Každý znak zpracuješ jednou → `O(n)`.
  Při `EnumerateRunes` si index počítej sám (`right++`), `IndexOf` ani
  `s[i]` už nesedí na runy.
- 🧨 `"abba"`: u druhého `a` je `last['a'] == 0`, jenže okno už začíná na
  indexu 2. Bez podmínky `prev >= left` levý okraj **couvne** a vyjde 3
  místo 2. (`left = Math.Max(left, prev + 1)` je totéž.)
- 🧨 „Pro každý začátek jdi doprava, dokud se znak neopakuje" je `O(n²)`, jakmile
  je v řetězci dlouhý úsek různých znaků. Test má 10^5 různých znaků za sebou.
- `last.TryGetValue(ch, out var prev)` je jeden lookup; `ContainsKey` + indexer
  jsou dva. Na 10^6 znacích to poznáš.

```bash
dotnet test hackerrank/tasks/02-longest-unique-substring            # tvoje řešení
dotnet test hackerrank/tasks/02-longest-unique-substring/solution   # vzorové řešení
```
