// DRILL 08 — BFS na mřížce
//
// Napiš:
//
//   public static class Grid
//   {
//       public static int ShortestPath(IReadOnlyList<string> grid)
//   }
//
// grid je obdélníková mřížka znaků: '.' volno, '#' zeď, 'S' start, 'E' cíl
// (každý právě jednou). Pohyb o 1 políčko ve 4 směrech. Vrať počet kroků
// nejkratší cesty S → E, nebo -1, když cesta neexistuje.
//
// Sval: `var queue = new Queue<(int R, int C)>();` + `Enqueue` / `Dequeue`,
// `var dist = new int[rows, cols];` + vyplnit -1 (slouží i jako visited),
// směry jako pole `(int, int)[] dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];`,
// kontrola hranic PŘED přístupem do gridu: `if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;`
// Žádná rekurze — mřížka v testu má 10^6 buněk.
//
// 🧨 `grid[-1]` v C# hodí IndexOutOfRangeException (Go panic), Python by
// tiše vrátil poslední řádek. Hranice tedy hlídej podmínkou, ne try/catch.
// 🧨 Navštívené v `List<(int, int)>` + `Contains` je O(n) na dotaz;
// `HashSet<(int, int)>` je OK, `bool[,]`/`int[,]` nejrychlejší.
// 🧨 Rekurzivní DFS na 10^6 buňkách shodí proces na „Stack overflow."
//
//   dotnet test hackerrank/drills/08-bfs-grid
