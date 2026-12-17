# Task 02 — Longest substring without repeating characters

**Časový limit: 15 minut** · HackerRank *Medium* · vzor: sliding window (proměnná šířka) ·
[Go verze](../../../../hackerrank/tasks/02-longest-unique-substring/README.md)

## Zadání

Given a string `s`, return the length of the longest substring that contains
no repeating characters.

```python
def longest_unique_substring(s: str) -> int
```

### Constraints

- `0 ≤ len(s) ≤ 10^6`
- `s` may contain any Unicode characters (UTF-8 encoded)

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

- „Character" znamená **znak**. V Go je `s[i]` bajt a musíš přes `[]rune`.
  Python `str` je posloupnost znaků (code pointů): `len("čočka") == 5` a
  `for ch in s` jde po znacích. Tahle past tu není. (V TS má emoji `length` 2, tady 1.)
- Okno proměnné šířky: pravý okraj jde vždy dopředu
  (`for right, ch in enumerate(s)`), levý skáče jen doprava — na index za
  poslední výskyt opakovaného znaku. Každý znak zpracuješ jednou → `O(n)`.
- 🧨 `"abba"`: u druhého `a` je `last["a"] == 0`, jenže okno už začíná na
  indexu 2. Bez podmínky `last[ch] >= left` levý okraj **couvne** a vyjde 3
  místo 2. (`left = max(left, last[ch] + 1)` je totéž.)
- 🧨 „Pro každý začátek jdi doprava, dokud se znak neopakuje" je `O(n²)`, jakmile
  je v řetězci dlouhý úsek různých znaků — a Unicode jich má přes milion. Test
  má 15 000 různých znaků za sebou.

```bash
uv run pytest hackerrank/tasks/02-longest-unique-substring            # tvoje řešení
uv run pytest hackerrank/tasks/02-longest-unique-substring/solution   # vzorové řešení
```
