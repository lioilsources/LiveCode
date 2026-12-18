// DRILL 06 — tentokrát píšeš testy ty (mutation testing v malém)
//
// Funkci `slugify` NEPÍŠEŠ, dostaneš ji jako parametr. Její specifikace:
//
//   1. výsledek je malými písmeny
//   2. zůstávají jen znaky a–z a 0–9; každý SOUVISLÝ úsek čehokoli jiného (mezery, interpunkce,
//      podtržítko, písmena s diakritikou) se nahradí JEDNOU pomlčkou
//   3. výsledek nezačíná ani nekončí pomlčkou
//   4. když nezbude nic (prázdný vstup, samé oddělovače) → ArgumentException
//
//   slugify("Hello, World!") == "hello-world"
//
// Napiš:
//
//   public static class SlugChecks
//   {
//       public static void Check(Func<string, string> slugify)
//   }
//
//  - dostane implementaci a ověří ji: `Assert.Equal(expected, slugify(...))` na hodnoty,
//    `Assert.Throws<ArgumentException>(() => slugify(...))` na bod 4
//  - správná implementace musí projít bez výjimky
//  - každá rozbitá implementace z DrillTests.cs (každá porušuje právě jedno pravidlo) musí
//    skončit výjimkou: selhaný Assert hází XunitException, přesně jako v normálním testu
//
// Test ti u každé přeživší mutace napíše, co tvoje kontroly nepokryly. Do DrillTests.cs
// se nedívej dřív, než budeš mít první verzi — pak je to nápověda.
//
// Sval: ke každému pravidlu aspoň jeden assert, pak okraje: začátek, konec, víc oddělovačů
//       za sebou, číslice, chybová větev. Přesně to, co píšeš, když interviewer řekne
//       „a jak bys to otestoval?".
//
//   dotnet test lessons/G6-testing-data/drills/06-write-the-tests
