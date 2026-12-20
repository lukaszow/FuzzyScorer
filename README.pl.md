# FuzzyScorer

[![NuGet](https://img.shields.io/nuget/v/FuzzyScorer)](https://www.nuget.org/packages/FuzzyScorer)
[![NuGet Downloads](https://img.shields.io/nuget/dt/FuzzyScorer)](https://www.nuget.org/packages/FuzzyScorer)
[![CI](https://github.com/lukaszow/FuzzyScorer/actions/workflows/ci.yml/badge.svg)](https://github.com/lukaszow/FuzzyScorer/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/github/license/lukaszow/FuzzyScorer)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11.0-512BD4)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![Demo](https://img.shields.io/badge/demo-live%20word%20cloud-blueviolet)](https://github.com/lukaszow/FuzzyScorer.Demo)

> [English documentation](README.md)

FuzzyScorer to biblioteka .NET, która zlicza słowa w zaszumionym tekście i scala literówki
z ich poprawnymi formami — `"aple"` i `"Apple"` są liczone jako `"apple"` — dając dokładne
częstotliwości słów w jednym wywołaniu. Dopasowanie jest **strukturalne** (odległość
Levenshteina), nie semantyczne: jest deterministyczne, działa w pełni offline i nie wymaga
modelu ani konfiguracji.

Dwa punkty wejścia, oba bez zależności:

- **`WordScorer`** — statyczne metody do szybkiej analizy częstotliwości i podobieństwa.
- **`IFuzzyScorer` / `FuzzyScorer`** — wstrzykiwalne, asynchroniczne API, które dodatkowo
  wykrywa literówki, wraz z numerami linii i sugestiami.

| W skrócie | |
|---|---|
| Pakiet | [`FuzzyScorer`](https://www.nuget.org/packages/FuzzyScorer) — MIT, zero zależności runtime |
| Środowisko | .NET 11 (`net11.0`) |
| Algorytm | odległość Levenshteina z konfigurowalnym progiem (0–50) |
| Wejście | surowy tekst — Unicode NFC, interpunkcja, apostrofy, myślniki i diakrytyki obsługiwane automatycznie |
| Wyjście | liczby wystąpień słów, grupy podobieństwa, lista literówek z numerami linii i sugestiami |
| Koszt | ~3 ms dla 10 000 słów bez scalania, ~10 ms ze scalaniem literówek (zob. [Wydajność](#wydajność)) |
| Bezpieczeństwo | twarde limity rozmiaru wejścia, liczby słów i budżetu porównań — brak nieograniczonej pracy kwadratowej |

## Zastosowania

Każdy z poniższych przypadków wychodzi z tego samego pomysłu: znormalizuj tekst, policz
słowa i pozwól niemal identycznym pisowniom scalić się w jedną grupę.

**Analiza tekstu**

- **Chmury słów z ankiet i opinii** — scal `"Excelent"` z `"Excellent"`, aby chmura
  odzwierciedlała prawdziwy konsensus, a nie dzieliła tej samej opinii na dwa wpisy.
- **Preprocessing NLP** — ujednolić słownik przed modelowaniem tematów lub embeddings;
  `"aple"` i `"apple"` stają się jedną cechą zamiast dwóch rzadkich.
- **Metryki jakości danych** — `result.Errors.Count / result.TotalWords` daje wskaźnik
  literówek na dokument, a każdy `ErrorEntry` niesie numery linii błędnych pisowni.

**Czyszczenie i dopasowywanie danych**

- **Deduplikacja rekordów** — wykryj duplikaty takie jak `"John"` / `"Jon"` w danych
  klientów lub produktów (najpierw potokuj pola na słowa — API porównuje słowa).
- **Walidacja importów** — pogrupuj ręcznie wpisane kategorie lub nazwy miast i wybierz
  wartość kanoniczną zamiast pięciu pisowni tego samego.
- **Klastrowanie logów i zgłoszeń** — uruchom `GroupWordsBySimilarity` na wcześniej
  potokowanych komunikatach, aby scalić powtarzalne błędy różniące się literówką.

**Treść i bezpieczeństwo**

- **Korekcja po OCR** — napraw skany, w których `l` (małe L) jest mylone z `I` (duże I):
  `"TlGER"` zostaje scalone z `"TIGER"`.
- **Wykrywanie spamu i obfuskacji** — wyłap słowa omijające proste filtry: `"M0ney"`,
  `"W4tch"`.
- **Wyszukiwanie i autouzupełnianie** — `AreWordsSimilar("aple", "apple", 1)` obsługuje
  podpowiedzi „czy chodziło o…" bez żadnego zewnętrznego serwisu.

### Kiedy tego nie używać

- **Podobieństwo semantyczne** — `"car"` i `"automobile"` nigdy się nie scalą; do znaczenia
  użyj embeddings.
- **Dopasowanie fonetyczne** — `"Lee"` i `"Leigh"` dzielą trzy edycje; użyj Soundex lub
  Metaphone.
- **Całe frazy lub rekordy** — biblioteka dopasowuje **słowa**, nie zdania; najpierw podziel
  pola na tokeny (albo użyj wyszukiwarki).
- **Bardzo duże słowniki** — grupowanie jest ograniczone do 10 000 000 porównań odrębnych
  słów; powyżej tego podziel wejście lub użyj dedykowanego indeksu.

## Demo na żywo

[**FuzzyScorer.Demo**](https://github.com/lukaszow/FuzzyScorer.Demo) to aplikacja Blazor
WebAssembly, która naprawia chmurę słów w przeglądarce na żywo: wklej zaszumiony tekst
i obserwuj, jak literówki scalają się w prawdziwe grupy w czasie rzeczywistym.

```bash
git clone https://github.com/lukaszow/FuzzyScorer.Demo
cd FuzzyScorer.Demo
dotnet run   # otwórz http://localhost:5231
```

Demo docelowo działa na .NET 10 i zostało zbudowane z wcześniejszą wersją pakietu (1.1.2),
więc ilustruje koncepcję, a nie aktualne API.

## Spis treści

- [Szybki start](#szybki-start)
- [Jak to działa](#jak-to-działa)
- [Architektura i diagramy](ARCHITECTURE.pl.md)
- [API](#api)
- [Opcje](#opcje-fuzzyscoreroptions)
- [Limity i bezpieczeństwo](#limity-i-bezpieczeństwo)
- [Wydajność](#wydajność)
- [FAQ](#faq)
- [Współpraca i dokumentacja](#współpraca-i-dokumentacja)
- [Licencja](#licencja)

## Szybki start

### Instalacja

```bash
dotnet add package FuzzyScorer
```

Wymaga [.NET 11.0 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). Pakiet zawiera
dokumentację XML dla pełnego IntelliSense.

### Zliczanie słów z łączeniem literówek

```csharp
using FuzzyScorer;

string text = "apple aple Apple";
var results = WordScorer.GroupSimilarWords(text, maxEditDistance: 1);

foreach (var word in results)
    Console.WriteLine($"{word.Text}: {word.Count}");

// Wynik:
// apple: 3
```

To cała biblioteka w jednym wywołaniu — bez konfiguracji i dodatkowych ustawień.

## Jak to działa

1. **Normalizacja** — tekst jest normalizowany do formy C Unicode, znaki interpunkcyjne są
   zastępowane spacjami, a słowa są dzielone na podstawie dowolnych białych znaków Unicode;
   apostrofy są usuwane, a myślniki na krańcach przycinane.
2. **Zliczanie** — słowa są porównywane bez rozróżniania wielkości liter.
3. **Łączenie** — słowa o odległości Levenshteina ≤ `maxEditDistance` są grupowane, a
   pierwsze wystąpienie staje się reprezentantem grupy.

**Uwaga:** FuzzyScorer działa strukturalnie, nie semantycznie. `"TIGER"` i `"TlGER"` zostaną
połączone, ale `"cat"` i `"dog"` nigdy.

## API

### Statyczne metody (`WordScorer`)

Wszystkie statyczne metody zwracają niezmienne instancje `WordScore` (tekst słowa + liczba
wystąpień) i nigdy nie zwracają `null`; kolekcje wyników są eksponowane jako
`IReadOnlyList<T>`. Każda metoda ma też przeciążenie przyjmujące
[`FuzzyScorerOptions`](#opcje-fuzzyscoreroptions).

#### `GetWordFrequencies(string? text[, CancellationToken ct])`

Dokładne zliczanie częstotliwości bez łączenia literówek (bez rozróżniania wielkości liter).

```csharp
var results = WordScorer.GetWordFrequencies("Apple apple APPLE");
// results: [ apple: 3 ]
```

#### `GroupSimilarWords(string? text, int maxEditDistance[, CancellationToken ct])`

Zliczanie **plus** łączenie literówek na podstawie odległości Levenshteina. Słowa w
odległości ≤ `maxEditDistance` od pierwszego wystąpienia są scalane.

- **Pierwsze wystąpienie** słowa staje się reprezentantem grupy — wyniki zależą od kolejności
  wejściowej.
- `maxEditDistance` musi być w zakresie 0–50.
- Przekaż `FuzzyScorerOptions`, aby kontrolować próg, minimalną długość słowa dla fuzzy,
  diakrytyki, tie-break i tryb grupowania.

```csharp
var results = WordScorer.GroupSimilarWords("apple aple apple", maxEditDistance: 1);
// results: [ apple: 3 ]
```

#### `AreWordsSimilar(string a, string b, int maxEditDistance)`

Szybkie sprawdzenie, czy `b` jest w odległości ≤ `maxEditDistance` od `a` (bez rozróżniania
wielkości liter). Rzuca `ArgumentNullException` dla `null` i `ArgumentOutOfRangeException`
dla odległości spoza zakresu 0–50.

```csharp
bool isTypo = WordScorer.AreWordsSimilar("aple", "apple", maxEditDistance: 1); // true
```

#### `GroupWordsBySimilarity(IEnumerable<string> words, int maxEditDistance, CancellationToken ct)`

Grupuje **wcześniej znormalizowaną listę słów** (bez parsowania tekstu). Każda wewnętrzna
lista to jedna grupa; pierwsze wystąpienie jest liderem.

```csharp
var groups = WordScorer.GroupWordsBySimilarity(
    new List<string> { "apple", "aple", "banana" },
    maxEditDistance: 1,
    CancellationToken.None);
// groups: [ [apple, aple], [banana] ]
```

### Opcje (`FuzzyScorerOptions`)

Każda statyczna metoda (oraz klasa `FuzzyScorer`) przyjmuje opcjonalny obiekt opcji:

| Właściwość | Domyślnie | Znaczenie |
|---|---|---|
| `MaxEditDistance` | `1` | Próg Levenshteina (0–50) |
| `MaxInputLength` | `1 000 000` | Tylko zaostrzenie; nie może przekroczyć twardego limitu |
| `MaxWordsPerText` | `10 000` | Tylko zaostrzenie |
| `MaxWordLength` | `256` | Tylko zaostrzenie; dłuższe słowa są pomijane |
| `MinWordLengthForFuzzy` | `0` | Krótsze słowa łączą się tylko z dokładnymi dopasowaniami (planowana domyślna wartość 4 w 3.0) |
| `IgnoreDiacritics` | `false` | Usuwa diakrytyki (`"café"` = `"cafe"`) |
| `StripEdgeHyphens` | `true` | Przycina myślniki na krańcach |
| `TieBreak` | `LongestThenOrdinal` | `FirstOccurrence`, `LongestThenOrdinal` lub `ReportAllTies` |
| `Grouping` | `Leader` | `Leader` lub `ConnectedComponents` (przechodnie) |

```csharp
var options = new FuzzyScorerOptions
{
    MaxEditDistance = 1,
    MinWordLengthForFuzzy = 4,
    IgnoreDiacritics = true,
    Grouping = GroupingMode.ConnectedComponents,
};

var results = WordScorer.GroupSimilarWords(text, options);
```

Limity w opcjach mogą tylko zaostrzyć przetwarzanie; wartości powyżej twardych limitów
z `WordScorer` rzucają `ArgumentOutOfRangeException`.

### Metody instancyjne (`FuzzyScorer` / `IFuzzyScorer`)

API przyjazne DI z wykrywaniem literówek. `IFuzzyScorer` eksponuje asynchroniczne
`ScoreAsync(text, sensitivity, ct)`; `FuzzyScorer` dodatkowo udostępnia synchroniczne
`Score(...)` i przeciążenia z opcjami.

#### `Score` / `ScoreAsync`

```csharp
FuzzyScorer scorer = new FuzzyScorer();
string text = "apple aple apple\nbanana cherry";

// na podstawie sensitivity
var result = await scorer.ScoreAsync(text, sensitivity: 0.02);
var same = scorer.Score(text, sensitivity: 0.02);

// na podstawie opcji
var custom = await scorer.ScoreAsync(text, new FuzzyScorerOptions
{
    MaxEditDistance = 1,
    MinWordLengthForFuzzy = 4,
});

Console.WriteLine($"Słów razem:    {result.TotalWords}");    // 5
Console.WriteLine($"Unikalne grupy: {result.UniqueGroups}"); // 4 (aple scalone z apple)

foreach (var error in result.Errors)
    Console.WriteLine($"Literówka '{error.Text}' (x{error.Occurrences}) -> '{error.SuggestedText}' w liniach: {string.Join(",", error.LineNumbers)}");
// Wynik:
// Literówka 'aple' (x1) -> 'apple' w liniach: 1
```

`sensitivity` (0.0–1.0) mapuje na maksymalną odległość edycji przez
`Math.Round(sensitivity × 50, MidpointRounding.AwayFromZero)`.

| sensitivity | max edit distance | zachowanie |
|---|---|---|
| 0.0 | 0 | tylko dokładne dopasowanie (bez rozróżniania wielkości liter) |
| 0.02 | 1 | łapie typowe literówki (`"aple"` → `"apple"`) |
| 0.5 | 25 | agresywne łączenie |
| 1.0 | 50 | maksymalna fuzziness |

Zwraca `FuzzyScorerResult`:
- **TotalWords** — całkowita liczba słów po normalizacji
- **UniqueGroups** — liczba unikalnych grup po łączeniu
- **MaxEditDistance** — próg użyty w danym przebiegu
- **WordGroups** — po jednym `WordGroup` na grupę (`Representative`, odrębne `Members`,
  łączny `Count`)
- **Errors** — wykryte potencjalne literówki: każda odrębna pisownia, która nie jest
  reprezentantem grupy, raportowana jako `ErrorEntry` (`Text`, `Occurrences`, `LineNumbers`,
  `SuggestedText`, `IsCertain`), posortowana według linii. `SuggestedText` to reprezentant,
  a `IsCertain` jest `false`, gdy kilka wariantów remisuje pod względem częstotliwości.
  W trybie `TieBreakMode.ReportAllTies` wszystkie remisujące warianty są raportowane z
  `SuggestedText = null`.
- Nazwy z 2.2.0 (`OriginalSize`, `CompressedSize`, `ErrorText`, `RepetitionCount`,
  `WordScore.Score`) pozostają jako aliasy `[Obsolete]` do końca linii 2.3.x.

### Reguły normalizacji

Przed analizą tekst jest:
- Normalizowany do **formy C** Unicode (kompozycja kanoniczna) — `"café"` zapisane z łączonym
  akcentem pasuje do formy prekomponowanej
- Opcjonalnie pozbawiany diakrytyków przy `IgnoreDiacritics = true` (`"café"` → `"cafe"`)
- Oczyszczany ze znaków kontrolnych i interpunkcyjnych, które są zastępowane spacjami
  (`"hello,world"` → `"hello world"`, `"foo.bar"` → `"foo bar"`); apostrofy są usuwane bez
  dzielenia słowa (`"don't"` → `"dont"`, `"John's"` → `"johns"`)
- Dzielony na słowa na podstawie **dowolnych** białych znaków Unicode (spacje, tabulatory,
  twarde spacje, separatory linii/akapitu, …)
- Przycinany z myślników na krańcach (chyba że `StripEdgeHyphens = false`); myślniki wewnątrz
  są zachowywane (`"well-known"` pozostaje)
- Porównywany bez rozróżniania wielkości liter

## Limity i bezpieczeństwo

- Wejście jest walidowane przed przetwarzaniem: maks. **1 000 000** znaków, **10 000** słów
  na tekst, **256** znaków na słowo, odległość edycji ograniczona do **50**.
- `FuzzyScorerOptions` może zaostrzyć limity; wartości powyżej twardych limitów rzucają
  `ArgumentOutOfRangeException`.
- Grupowanie jest ograniczone twardym budżetem **10 000 000** porównań odległości edycji
  (`WordScorer.MaxSimilarityComparisons`); przekroczenie rzuca `ArgumentException` zamiast
  niezwiązanego czasowo przetwarzania kwadratowego.
- Każde **odrębne** słowo jest porównywane z liderami grup tylko raz; powtórzone wystąpienia
  korzystają z przypisanej grupy i nie zużywają budżetu.
- Progi **1–2** korzystają z indeksu wariantów delecyjnych, próg **3** z drzewa BK dla dużych
  wejść, a większe progi ze skanowania liniowego z wczesnym wyjściem.
- Odległość Levenshteina liczona jest w pasmach, z wczesnym przerwaniem po przekroczeniu progu
  i pamięcią `O(min(n, m))` z buforami z puli.
- Słowa dłuższe niż 256 znaków są **cicho pomijane** (nie jest to błąd).
- Limity są publicznymi stałymi (`const`) na `WordScorer` (`MaxInputLength`, `MaxWordsPerText`,
  `MaxWordLength`, `MaxEditDistanceLimit`, `MaxSimilarityComparisons`) — są to stałe czasu
  kompilacji i nie można ich zmieniać w runtime.
- Brak niebezpiecznego kodu, brak niezarządzanej pamięci, brak zależności runtime poza .NET BCL.
- Anulowanie: każda długotrwała ścieżka akceptuje `CancellationToken` — przez przeciążenia
  metod statycznych oraz jako wymagany parametr w `ScoreAsync` / `GroupWordsBySimilarity`.
- Wyniki są niezmienne (`WordScore`, `FuzzyScorerResult`, `ErrorEntry`) — walidowane przy
  konstrukcji, tylko do odczytu później.

Pełny model zagrożeń i proces zgłaszania: [SECURITY.md](SECURITY.md).

## Wydajność

Pomiary BenchmarkDotNet na unikalnych słowach o długości 4–10 znaków (metodologia i wyniki
przed/po w [`benchmarks/RESULTS.md`](benchmarks/RESULTS.md)):

| Scenariusz | Czas | Alokacje |
|---|---:|---:|
| `GroupSimilarWords`, 10 000 słów, `maxEditDistance: 1` | 9,9 ms | 6,3 MB |
| `GroupSimilarWords`, 10 000 słów, `maxEditDistance: 2` | 43 ms | 17 MB |
| `GroupSimilarWords`, 1 000 słów, `maxEditDistance: 1` | 0,85 ms | 0,63 MB |
| `GetWordFrequencies`, 10 000 słów | 3,3 ms | 2,6 MB |

Przed wersją 2.2.0 grupowanie 10 000 słów przekraczało budżet porównań i rzucało
`ArgumentException`. Uruchom pomiary samodzielnie:

```bash
dotnet run -c Release --project benchmarks/FuzzyScorer.Benchmarks
```

## FAQ

**Czy FuzzyScorer rozumie znaczenie?**
Nie. Działa strukturalnie (Levenshtein), nie semantycznie. `"TIGER"` i `"TlGER"` pasują;
`"cat"` i `"dog"` nigdy.

**Jak wykrywać literówki?**
Użyj `IFuzzyScorer.ScoreAsync` — raportuje każdą odrębną pisownię, która nie jest
reprezentantem grupy (najczęstsze słowo, potem najdłuższe, potem kolejność porządkowa),
z numerami linii (1-based).

**Czy działa dla języków innych niż angielski?**
Tak. Tekst jest normalizowany do Unicode NFC i dzielony na dowolnych białych znakach
Unicode, więc akcentowane i niełacińskie pisma działają od razu. Ustaw
`IgnoreDiacritics = true`, jeśli `"café"` ma pasować do `"cafe"`.

**Czy można dopasowywać nazwy lub frazy zamiast pojedynczych słów?**
Nie — API operuje na tokenach. Najpierw podziel rekord na pola/tokeny i porównuj je po
kolei (albo grupuj przez `GroupWordsBySimilarity`).

**Co się dzieje ze słowami dłuższymi niż 256 znaków?**
Są cicho pomijane.

**Czy wymagana jest konfiguracja lub DI?**
Nie. Metody statyczne działają od razu; API instancyjne to po prostu `new FuzzyScorer()`.

## Współpraca i dokumentacja

- [ARCHITECTURE.pl.md](ARCHITECTURE.pl.md) — architektura komponentów i diagramy użycia
- [CONTRIBUTING.md](CONTRIBUTING.md) — budowanie, testy i zasady pull requestów
- [DEVELOPMENT.md](DEVELOPMENT.md) — konfiguracja środowiska lokalnego
- [SECURITY.md](SECURITY.md) — model zagrożeń i zgłaszanie podatności
- [CHANGELOG.md](CHANGELOG.md) — historia wydań
- [benchmarks/RESULTS.md](benchmarks/RESULTS.md) — metodologia i wyniki benchmarków
- [FuzzyScorer.Demo](https://github.com/lukaszow/FuzzyScorer.Demo) — demo Blazor WebAssembly

## Licencja

MIT — zobacz [LICENSE](LICENSE).
