# DRILL 06 — tentokrát píšeš testy ty (mutation testing v malém)
#
# Funkci `slugify(text: str) -> str` NEPÍŠEŠ, dostaneš ji. Její specifikace:
#
#   1. výsledek je malými písmeny
#   2. zůstávají jen znaky a–z a 0–9; každý SOUVISLÝ úsek čehokoli jiného (mezery, interpunkce,
#      podtržítko, písmena s diakritikou) se nahradí JEDNOU pomlčkou
#   3. výsledek nezačíná ani nekončí pomlčkou
#   4. když nezbude nic (prázdný vstup, samé oddělovače) → ValueError
#
#   slugify("Hello, World!") == "hello-world"
#
# Napiš:
#
#   def check_slugify(slugify: Callable[[str], str]) -> None
#
#  - dostane implementaci a ověří ji: `assert` na hodnoty, `pytest.raises` na bod 4
#  - správná implementace musí projít bez výjimky
#  - každá rozbitá implementace z testu (každá porušuje právě jedno pravidlo) musí skončit
#    chybou: AssertionError z `assert`, případně selhání `pytest.raises`
#
# Test ti u každé přeživší chyby napíše, co tvoje kontroly nepokryly.
#
# Sval: ke každému pravidlu aspoň jeden assert, pak okraje: začátek, konec, víc oddělovačů
#       za sebou, číslice, chybová větev. Přesně to, co píšeš, když interviewer řekne
#       „a jak bys to otestoval?".
#
#   uv run pytest lessons/F6-testing-data/drills/06-write-the-tests
