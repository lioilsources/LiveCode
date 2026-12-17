# Kolekce: dict idiomy, Counter / defaultdict / deque / heapq / OrderedDict,
# pasti řazení, jednorázové generátory, groupby, mutace při iteraci.
#   uv run python lessons/F2-typing-dataclasses-errors/examples/04-collections-pitfalls.py

import heapq
from collections import Counter, OrderedDict, defaultdict, deque
from collections.abc import Iterator
from itertools import batched, chain, count, groupby, islice
from typing import NamedTuple

# 1) dict idiomy --------------------------------------------------------------
print("1) dict")
stock = {"apple": 0, "pear": 5}
print("  get:", stock.get("kiwi"), stock.get("kiwi", 0), "| 🧨 `or` spolkne 0:", stock.get("apple") or 99)
tags: dict[str, list[str]] = {}
tags.setdefault("py", []).append("typing")  # „dej mi hodnotu, a když není, založ ji"
tags.setdefault("py", []).append("asyncio")
print("  setdefault:", tags)
defaults, overrides = {"port": 8080, "debug": 0}, {"debug": 1}
print("  merge (pravý vyhrává):", defaults | overrides, "| pořadí vložení:", list(defaults | overrides))
print("  items:", [f"{k}={v}" for k, v in stock.items()], "| `for k in d` dává klíče:", list(stock))

# 2) Counter ------------------------------------------------------------------
print("2) Counter")
words = "the cat and the hat and the bat".split()
freq = Counter(words)
print("  freq:", freq)
print("  chybějící klíč je 0 a nezaloží se:", freq["dog"], "dog" in freq)
print("  most_common(3):", freq.most_common(3), "← shody v pořadí prvního výskytu")
top3 = sorted(freq.items(), key=lambda kv: (-kv[1], kv[0]))[:3]
print("  sorted + (-count, word):", top3, "← shody abecedně")

# 3) defaultdict --------------------------------------------------------------
print("3) defaultdict")
orders = [("o1", "paid"), ("o2", "open"), ("o3", "paid")]
by_status: defaultdict[str, list[str]] = defaultdict(list)
for order_id, status in orders:
    by_status[status].append(order_id)  # Go: m[k] = append(m[k], v)
print("  groups:", dict(by_status))
_ = by_status["cancelled"]  # 🧨 pouhé ČTENÍ chybějícího klíče ho založí
print("  po čtení ['cancelled']:", dict(by_status), "→ ven vracej dict(groups)")

# 4) deque a heapq ------------------------------------------------------------
print("4) deque / heapq")
queue = deque([1, 2, 3])
queue.append(4)
queue.appendleft(0)
print("  fronta:", queue.popleft(), queue.pop(), list(queue), "| list.pop(0) je O(n), deque.popleft() O(1)")
window: deque[int] = deque(maxlen=3)  # posuvné okno: starý prvek vypadne sám
for n in range(6):
    window.append(n)
print("  maxlen=3:", list(window))

heap = [5, 1, 4]
heapq.heapify(heap)  # MIN-halda nad obyčejným listem
heapq.heappush(heap, 0)
print("  heappop ×2:", heapq.heappop(heap), heapq.heappop(heap), "| zbytek:", heap)
print("  nlargest / nsmallest:", heapq.nlargest(2, [5, 1, 4, 9]), heapq.nsmallest(2, [5, 1, 4, 9]))
jobs: list[tuple[int, int, str]] = []  # (priorita, pořadové číslo, úloha): číslo rozhodne shody
for seq, (prio, job) in enumerate([(2, "email"), (1, "backup"), (2, "report")]):
    heapq.heappush(jobs, (prio, seq, job))
print("  priority queue:", [heapq.heappop(jobs)[2] for _ in range(3)])
maxheap = [-x for x in (5, 1, 4)]  # max-halda = záporná čísla
heapq.heapify(maxheap)
print("  max přes negaci:", -heapq.heappop(maxheap))

# 5) OrderedDict = LRU v pár řádcích ------------------------------------------
print("5) OrderedDict")
lru: OrderedDict[str, int] = OrderedDict(a=1, b=2, c=3)
lru.move_to_end("a")  # „a" bylo právě použité
evicted = lru.popitem(last=False)  # vyhoď nejdéle nepoužitý
print("  move_to_end + popitem(last=False):", evicted, list(lru))


# 6) Řazení -------------------------------------------------------------------
class Player(NamedTuple):
    name: str
    score: int
    team: str


print("6) sort")
nums = [10, 9, 1, 100]
print("  sorted(čísla):", sorted(nums), "← číselně, žádná JS past")
result = nums.sort()  # 🧨 řadí na místě a vrací None
print("  nums.sort() vrací:", result, "| nums je teď:", nums)
mixed_case = ["bob", "Zed", "ann"]
print("  velká písmena napřed:", sorted(mixed_case), "| key=str.lower:", sorted(mixed_case, key=str.lower))
try:
    sorted([3, "a", 1])  # type: ignore[type-var]  # mypy: … of "sorted" cannot be "object"
except TypeError as e:
    print("  smíšené typy → TypeError:", e)

players = [
    Player("cyril", 7, "red"),
    Player("ann", 9, "blue"),
    Player("bob", 7, "red"),
    Player("dan", 7, "blue"),
]
by_score = sorted(players, key=lambda p: p.score, reverse=True)
print("  stabilní (shody v původním pořadí):", [p.name for p in by_score])
multi = sorted(players, key=lambda p: (-p.score, p.name))
print("  score ↓, name ↑ přes tuple:", [p.name for p in multi])
wrong = sorted(players, key=lambda p: (p.score, p.name), reverse=True)
print("  🧨 reverse=True otočí OBA klíče:", [p.name for p in wrong])
two_pass = sorted(sorted(players, key=lambda p: p.name), key=lambda p: p.team, reverse=True)
print("  team ↓, name ↑ (dva stringy → dva průchody):", [f"{p.team}:{p.name}" for p in two_pass])
print("  vstup beze změny:", [p.name for p in players])

# 7) Generátor je líný a JEDNORÁZOVÝ -----------------------------------------
print("7) generátory")
squares = (n * n for n in range(4))  # kulaté závorky = generator expression, nic se ještě nepočítá
print("  první průchod:", list(squares), "| druhý průchod:", list(squares), "🧨")
gen = (n for n in [3, 1, 2])
print("  `in` generátor spotřebuje:", 1 in gen, "→ zbylo:", list(gen))
lengths = map(len, ["a", "bb"])  # map / filter / zip vrací taky iterátor, ne list
print("  map:", type(lengths).__name__, "| sum:", sum(lengths), "| podruhé:", sum(lengths))


def stream_rows() -> Iterator[str]:  # funkce s `yield` = generátor; volání nic nespustí
    for i in count():  # nekonečný zdroj: díky `yield` se čte po jednom
        print(f"    (vyrábím row{i})")
        yield f"row{i}"


rows = stream_rows()
print("  po zavolání ještě nic neběželo:", type(rows).__name__)
print("  islice z nekonečného generátoru:", list(islice(rows, 2)))
print("  batched:", list(batched(range(7), 3, strict=False)), "| chain:", list(chain([1, 2], (3,), "ab")))

# 8) groupby potřebuje seřazený vstup ----------------------------------------
print("8) groupby")
events = [("a", 1), ("b", 2), ("a", 3)]
raw_groups = [(k, [v for _, v in g]) for k, g in groupby(events, key=lambda e: e[0])]
print("  neseřazeno 🧨:", raw_groups, "← 'a' dvakrát; dict(...) by první skupinu tiše přepsal")
by_key = sorted(events, key=lambda e: e[0])
ok_groups = [(k, [v for _, v in g]) for k, g in groupby(by_key, key=lambda e: e[0])]
print("  po sorted:", ok_groups)

# 9) any / all / min na prázdném vstupu --------------------------------------
print("9) prázdný vstup")
empty: list[int] = []
print("  all([]):", all(empty), "| any([]):", any(empty), "| sum([]):", sum(empty))
try:
    min(empty)
except ValueError as e:
    print("  min([]) → ValueError:", e, "| min([], default=None):", min(empty, default=None))

# 10) Mutace při iteraci ------------------------------------------------------
print("10) mutace při iteraci")
nums = [1, 2, 2, 3, 4, 4, 5]
for n in nums:
    if n % 2 == 0:
        nums.remove(n)  # 🧨 posune prvky pod rukama, iterace jeden přeskočí
print("  list.remove ve smyčce:", nums, "← sudá čísla zůstala")
nums = [1, 2, 2, 3, 4, 4, 5]
print("  nový list:", [n for n in nums if n % 2 != 0])
cache = {"a": 1, "b": 0, "c": 0}
try:
    for key in cache:
        if cache[key] == 0:
            del cache[key]
except RuntimeError as e:
    print("  del v dictu → RuntimeError:", e)
for key in list(cache):  # iteruj přes kopii klíčů
    if cache[key] == 0:
        del cache[key]
print("  přes list(cache):", cache)

# Výstup:
# 1) dict
#   get: None 0 | 🧨 `or` spolkne 0: 99
#   setdefault: {'py': ['typing', 'asyncio']}
#   merge (pravý vyhrává): {'port': 8080, 'debug': 1} | pořadí vložení: ['port', 'debug']
#   items: ['apple=0', 'pear=5'] | `for k in d` dává klíče: ['apple', 'pear']
# 2) Counter
#   freq: Counter({'the': 3, 'and': 2, 'cat': 1, 'hat': 1, 'bat': 1})
#   chybějící klíč je 0 a nezaloží se: 0 False
#   most_common(3): [('the', 3), ('and', 2), ('cat', 1)] ← shody v pořadí prvního výskytu
#   sorted + (-count, word): [('the', 3), ('and', 2), ('bat', 1)] ← shody abecedně
# 3) defaultdict
#   groups: {'paid': ['o1', 'o3'], 'open': ['o2']}
#   po čtení ['cancelled']: {'paid': ['o1', 'o3'], 'open': ['o2'], 'cancelled': []} → ven vracej dict(groups)
# 4) deque / heapq
#   fronta: 0 4 [1, 2, 3] | list.pop(0) je O(n), deque.popleft() O(1)
#   maxlen=3: [3, 4, 5]
#   heappop ×2: 0 1 | zbytek: [4, 5]
#   nlargest / nsmallest: [9, 5] [1, 4]
#   priority queue: ['backup', 'email', 'report']
#   max přes negaci: 5
# 5) OrderedDict
#   move_to_end + popitem(last=False): ('b', 2) ['c', 'a']
# 6) sort
#   sorted(čísla): [1, 9, 10, 100] ← číselně, žádná JS past
#   nums.sort() vrací: None | nums je teď: [1, 9, 10, 100]
#   velká písmena napřed: ['Zed', 'ann', 'bob'] | key=str.lower: ['ann', 'bob', 'Zed']
#   smíšené typy → TypeError: '<' not supported between instances of 'str' and 'int'
#   stabilní (shody v původním pořadí): ['ann', 'cyril', 'bob', 'dan']
#   score ↓, name ↑ přes tuple: ['ann', 'bob', 'cyril', 'dan']
#   🧨 reverse=True otočí OBA klíče: ['ann', 'dan', 'cyril', 'bob']
#   team ↓, name ↑ (dva stringy → dva průchody): ['red:bob', 'red:cyril', 'blue:ann', 'blue:dan']
#   vstup beze změny: ['cyril', 'ann', 'bob', 'dan']
# 7) generátory
#   první průchod: [0, 1, 4, 9] | druhý průchod: [] 🧨
#   `in` generátor spotřebuje: True → zbylo: [2]
#   map: map | sum: 3 | podruhé: 0
#   po zavolání ještě nic neběželo: generator
#     (vyrábím row0)
#     (vyrábím row1)
#   islice z nekonečného generátoru: ['row0', 'row1']
#   batched: [(0, 1, 2), (3, 4, 5), (6,)] | chain: [1, 2, 3, 'a', 'b']
# 8) groupby
#   neseřazeno 🧨: [('a', [1]), ('b', [2]), ('a', [3])] ← 'a' dvakrát; dict(...) by první skupinu tiše přepsal
#   po sorted: [('a', [1, 3]), ('b', [2])]
# 9) prázdný vstup
#   all([]): True | any([]): False | sum([]): 0
#   min([]) → ValueError: min() iterable argument is empty | min([], default=None): None
# 10) mutace při iteraci
#   list.remove ve smyčce: [1, 2, 3, 4, 5] ← sudá čísla zůstala
#   nový list: [1, 3, 5]
#   del v dictu → RuntimeError: dictionary changed size during iteration
#   přes list(cache): {'a': 1}
