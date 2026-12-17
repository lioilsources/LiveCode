import re
from collections.abc import Callable

import pytest

from drill import check_slugify

type Slugify = Callable[[str], str]


def _non_empty(slug: str) -> str:
    if not slug:
        raise ValueError("nothing left to slugify")
    return slug


# --- dvě správné implementace: kontrola nesmí záviset na tom, JAK je funkce napsaná ---


def slugify_regex(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-"))


def slugify_loop(text: str) -> str:
    words: list[str] = []
    word = ""
    for char in text.lower():
        if char in "abcdefghijklmnopqrstuvwxyz0123456789":
            word += char
        elif word:
            words.append(word)
            word = ""
    if word:
        words.append(word)
    return _non_empty("-".join(words))


# --- rozbité implementace: každá porušuje právě jedno pravidlo ---------------------------


def keeps_case(text: str) -> str:
    return _non_empty(re.sub(r"[^a-zA-Z0-9]+", "-", text).strip("-"))


def one_dash_per_character(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z0-9]", "-", text.lower()).strip("-"))


def keeps_underscore(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z0-9_]+", "-", text.lower()).strip("-"))


def keeps_accented_letters(text: str) -> str:
    return _non_empty(re.sub(r"[\W_]+", "-", text.lower()).strip("-"))  # \w bere i „é"


def drops_digits(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z]+", "-", text.lower()).strip("-"))


def deletes_punctuation(text: str) -> str:
    without_punctuation = re.sub(r"[^a-z0-9\s]+", "", text.lower())
    return _non_empty(re.sub(r"\s+", "-", without_punctuation).strip("-"))


def keeps_leading_dash(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z0-9]+", "-", text.lower()).rstrip("-"))


def keeps_trailing_dash(text: str) -> str:
    return _non_empty(re.sub(r"[^a-z0-9]+", "-", text.lower()).lstrip("-"))


def never_raises(text: str) -> str:
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


def raises_only_for_empty_string(text: str) -> str:
    if not text:
        raise ValueError("empty input")
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


MUTANTS: list[tuple[Slugify, str]] = [
    (keeps_case, "pravidlo 1: neověřuješ, že výsledek je malými písmeny"),
    (one_dash_per_character, "pravidlo 2: zkus víc oddělovačů za sebou, třeba 'a  -  b'"),
    (keeps_underscore, "pravidlo 2: podtržítko je taky oddělovač ('snake_case')"),
    (keeps_accented_letters, "pravidlo 2: písmeno s diakritikou je oddělovač ('café')"),
    (drops_digits, "pravidlo 2: číslice mají zůstat ('top 10')"),
    (deletes_punctuation, "pravidlo 2: interpunkce bez mezer okolo se mění na pomlčku, nemaže se ('rock&roll')"),
    (keeps_leading_dash, "pravidlo 3: zkus vstup, který ZAČÍNÁ oddělovačem"),
    (keeps_trailing_dash, "pravidlo 3: zkus vstup, který KONČÍ oddělovačem"),
    (never_raises, "pravidlo 4: neověřuješ ValueError pro prázdný vstup"),
    (raises_only_for_empty_string, "pravidlo 4: ValueError má přijít i pro samé oddělovače ('!!!')"),
]


@pytest.mark.parametrize("slugify", [slugify_regex, slugify_loop], ids=["regex", "loop"])
def test_a_correct_implementation_passes(slugify: Slugify) -> None:
    check_slugify(slugify)  # spadlo to tady? Kontrola tvrdí něco, co ve specifikaci není.


@pytest.mark.parametrize(("mutant", "hint"), MUTANTS, ids=[mutant.__name__ for mutant, _ in MUTANTS])
def test_a_broken_implementation_is_caught(mutant: Slugify, hint: str) -> None:
    try:
        check_slugify(mutant)
    except (Exception, pytest.fail.Exception):  # AssertionError i „DID NOT RAISE" z pytest.raises
        return
    pytest.fail(f"check_slugify nepoznala rozbitou implementaci `{mutant.__name__}`. {hint}")
