# FuzzyScorer — Architektura i diagramy użycia

Ten dokument wyjaśnia, jak zbudowany jest FuzzyScorer i jak korzystać z jego publicznego API.
Widok komponentów oparty jest na dekompozycji z [modelu C4](https://c4model.com/) poziom 3
z notacją `«component»` z [UML 2.5](https://www.uml.org/), a widoki runtime na konwencjach
diagramów sekwencji UML. Wszystkie diagramy są renderowane przez Mermaid.

> Wersja angielska: [ARCHITECTURE.md](ARCHITECTURE.md)

## Spis treści

- [1. Architektura komponentów (C4 poziom 3)](#1-architektura-komponentów-c4-poziom-3)
- [2. Wybór punktu wejścia](#2-wybór-punktu-wejścia)
- [3. Użycie: wykrywanie literówek przez IFuzzyScorer](#3-użycie-wykrywanie-literówek-przez-ifuzzyscorer)
- [4. Użycie: ścieżki statyczne WordScorer](#4-użycie-ścieżki-statyczne-wordscorer)
- [Notatki projektowe](#notatki-projektowe)

## 1. Architektura komponentów (C4 poziom 3)

FuzzyScorer jest dostarczany jako jedna biblioteka `net11.0` bez zależności runtime. Dwie
publiczne fasady (`WordScorer` oraz `IFuzzyScorer` / `FuzzyScorer`) są cienkimi punktami
wejścia nad wspólnym wewnętrznym potokiem: normalizacją, zliczaniem, grupowaniem
podobieństwa i budowaniem wyniku.

```mermaid
flowchart TB
    app["Aplikacja / usługa hostująca"]
    static["«component»<br/><b>WordScorer</b><br/>fasada statyczna"]
    instance["«component»<br/><b>IFuzzyScorer / FuzzyScorer</b><br/>fasada instancyjna"]
    options["«component»<br/><b>FuzzyScorerOptions + enumy</b><br/>walidowane przez obie fasady<br/>limity, odległość edycji,<br/>normalizacja, tie-break, grupowanie"]
    normalizer["«component»<br/><b>Normalizacja i tokenizacja</b><br/>NFC, interpunkcja, apostrofy,<br/>linie, limity wejścia"]
    counter["«component»<br/><b>Zliczanie częstotliwości</b><br/>bez wielkości liter,<br/>kolejność pierwszego wystąpienia"]
    grouper["«component»<br/><b>Grupowanie i dopasowanie</b><br/>leader / spójne składowe,<br/>budżet, indeksy, Levenshtein"]
    typo["«component»<br/><b>Reprezentant i analiza literówek</b><br/>tie-break, numery linii,<br/>sugestie, pewność"]
    models["«component»<br/><b>Modele wyników</b><br/>WordScore, FuzzyScorerResult,<br/>WordGroup, ErrorEntry"]

    app -->|"API statyczne"| static
    app -->|"IFuzzyScorer / DI"| instance
    app -->|"opcjonalne opcje"| options
    static --> normalizer
    instance --> normalizer
    normalizer -->|"słowa"| counter
    normalizer -->|"słowa"| grouper
    grouper -->|"grupy"| typo
    counter -->|"WordScore"| models
    grouper -->|"WordScore (static)"| models
    typo -->|"FuzzyScorerResult"| models
```

## 2. Wybór punktu wejścia

Użyj statycznego API `WordScorer`, gdy masz surowy tekst lub gotowe tokeny i potrzebujesz
zliczeń albo grup. Użyj `IFuzzyScorer`, gdy potrzebujesz diagnostyki literówek (numery linii,
sugestie i pewność) albo chcesz wstrzyknąć scorer przez DI.

```mermaid
flowchart LR
    app["Aplikacja / usługa hostująca"]

    use1["Dokładne częstotliwości słów"] --> freq["WordScorer.GetWordFrequencies(text, options?, ct?)"]
    use2["Scalone zliczenia z surowego tekstu"] --> groupText["WordScorer.GroupSimilarWords(text, k lub options, ct?)"]
    use3["Grupy z gotowych tokenów"] --> groupWords["WordScorer.GroupWordsBySimilarity(words, k lub options, ct)"]
    use4["Sprawdzenie podobieństwa pary"] --> similar["WordScorer.AreWordsSimilar(a, b, k lub options)"]
    use5["Literówki, numery linii i sugestie"] --> score["IFuzzyScorer.ScoreAsync(text, sensitivity, ct)<br/>FuzzyScorer.Score / ScoreAsync(text, options, ct)"]

    app --> use1
    app --> use2
    app --> use3
    app --> use4
    app --> use5

    freq --> out1["IReadOnlyList z WordScore"]
    groupText --> out1
    groupWords --> out2["IReadOnlyList z grupami stringów"]
    similar --> out3["bool"]
    score --> out4["FuzzyScorerResult"]
```

## 3. Użycie: wykrywanie literówek przez IFuzzyScorer

To główna ścieżka end-to-end: normalizacja, indeksowanie częstotliwości i linii, grupowanie
podobieństwa, wybór reprezentanta i budowa wyniku.

```mermaid
sequenceDiagram
    autonumber
    actor App as Aplikacja hostująca
    participant FS as IFuzzyScorer / FuzzyScorer
    participant WS as WordScorer
    participant Idx as Indeks kandydatów

    App->>FS: ScoreAsync(text,<br/>sensitivity lub options, ct)
    alt przeciążenie z sensitivity
        FS->>FS: Walidacja 0.0-1.0<br/>k = Round(sensitivity * 50)
    else przeciążenie z options
        FS->>FS: options.Validate()
    end
    FS->>FS: ThrowIfCancellationRequested()
    Note over FS,WS: ScoreAsync uruchamia Analyze w puli wątków,<br/>Score robi to synchronicznie
    FS->>WS: NormalizeAndExtractWordsWithLines(<br/>text, options, ct)
    Note over WS: Egzekwuje limity wejścia,<br/>liczby słów i długości słowa
    WS-->>FS: Lista par (słowo, numer linii)
    FS->>FS: Zbuduj mapy częstotliwości i linii
    FS->>WS: BuildSimilarityGroups(<br/>words, options, ct)
    opt GroupingMode.Leader i k > 0
        WS->>Idx: FindFirstMatch / Add
        Note over WS,Idx: k = 1-2: indeks delecyjny<br/>k = 3 (3000+ słów): BK-tree<br/>inaczej: skan liniowy
        Idx-->>WS: Indeks grupy lub brak
    end
    Note over WS: ConnectedComponents porównuje pary bezpośrednio<br/>Budżet: maks. 10 000 000 obliczeń odległości edycji
    WS-->>FS: Grupy podobieństwa
    FS->>FS: Wybór reprezentanta (tie-break)<br/>zbierz elementy ErrorEntry
    FS-->>App: FuzzyScorerResult<br/>(Task w ScoreAsync)
```

## 4. Użycie: ścieżki statyczne WordScorer

Statyczne API wychodzi od surowego tekstu (`GroupSimilarWords`, `GetWordFrequencies`) albo od
gotowej sekwencji tokenów (`GroupWordsBySimilarity`). Diagram pokazuje wspólną ścieżkę
grupowania dla `GroupSimilarWords`.

```mermaid
sequenceDiagram
    autonumber
    actor App as Aplikacja hostująca
    participant WS as WordScorer
    participant Norm as Normalizator
    participant Group as Silnik grupowania
    participant Match as Indeks / Levenshtein

    App->>WS: GroupSimilarWords(text,<br/>k lub options, ct)
    WS->>WS: Walidacja opcji i limitów
    WS->>Norm: NormalizeAndExtractWords(<br/>text, options, ct)
    Norm-->>WS: Słowa w kolejności<br/>pierwszego wystąpienia
    WS->>Group: BuildSimilarityGroups(<br/>words, options, ct)
    alt GroupingMode.Leader
        loop Każde odrębne słowo (bez wielkości liter)
            Group->>Match: Znajdź pierwszego pasującego lidera
            Match-->>Group: Indeks dopasowania lub brak
            Group->>Group: Dołącz do grupy lub utwórz lidera
        end
    else GroupingMode.ConnectedComponents
        Group->>Match: Porównaj odrębne pary
        Group->>Group: Połącz podobne słowa
    end
    Note over Group: Powtórzone wystąpienia korzystają<br/>z grupy bez zużycia budżetu
    Group-->>WS: Grupy ze wszystkimi wystąpieniami
    WS-->>App: IReadOnlyList z WordScore<br/>(lider, liczba)
```

## Notatki projektowe

- **Jeden silnik, dwie fasady.** `FuzzyScorer` korzysta z `WordScorer` przy normalizacji i
  grupowaniu podobieństwa; dodaje śledzenie linii, wybór reprezentanta i raportowanie literówek.
- **Deterministycznie i offline.** Normalizacja Unicode NFC, porównania
  `OrdinalIgnoreCase` i odległość Levenshteina nie wymagają modeli, usług zewnętrznych ani
  konfiguracji.
- **Bezpieczeństwo przez konstrukcję.** `FuzzyScorerOptions` może tylko zaostrzać twarde limity
  z `WordScorer`; budżet porównań ogranicza pracę grupowania; wyniki są niezmienne.
- **Anulowanie wszędzie.** Długo działające ścieżki publiczne przyjmują `CancellationToken`;
  wewnętrzne pętle sprawdzają go między słowami i liniami.
- **Opcjonalne DI.** `FuzzyScorer` jest bezstanowy i implementuje `IFuzzyScorer`. Można
  zarejestrować go w kontenerze hosta z dowolnym czasem życia (np. singleton), jeśli wolisz
  wstrzykiwanie zamiast `new FuzzyScorer()`.
