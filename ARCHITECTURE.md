# FuzzyScorer — Architecture & Usage Diagrams

This document explains how FuzzyScorer is structured and how its public APIs are used.
The component view follows the [C4 model](https://c4model.com/) Level 3 decomposition with
[UML 2.5](https://www.uml.org/) `«component»` notation, and the runtime views use UML
sequence diagram conventions. All diagrams are rendered with Mermaid.

> Polish version: [ARCHITECTURE.pl.md](ARCHITECTURE.pl.md)

## Contents

- [1. Component architecture (C4 Level 3)](#1-component-architecture-c4-level-3)
- [2. Choosing an entry point](#2-choosing-an-entry-point)
- [3. Usage: typo detection with IFuzzyScorer](#3-usage-typo-detection-with-ifuzzyscorer)
- [4. Usage: static WordScorer paths](#4-usage-static-wordscorer-paths)
- [Design notes](#design-notes)

## 1. Component architecture (C4 Level 3)

FuzzyScorer ships as a single `net11.0` library with zero runtime dependencies. The two
public façades (`WordScorer` and `IFuzzyScorer` / `FuzzyScorer`) are thin entry points over a
shared internal pipeline: normalization, counting, similarity grouping, and result assembly.

```mermaid
flowchart TB
    app["Host application / service"]
    static["«component»<br/><b>WordScorer</b><br/>static facade"]
    instance["«component»<br/><b>IFuzzyScorer / FuzzyScorer</b><br/>instance facade"]
    options["«component»<br/><b>FuzzyScorerOptions + enums</b><br/>validated by both facades<br/>limits, edit distance,<br/>normalization, tie-break, grouping"]
    normalizer["«component»<br/><b>Normalization & Tokenization</b><br/>NFC, punctuation, apostrophes,<br/>lines, input limits"]
    counter["«component»<br/><b>Frequency Counting</b><br/>case-insensitive,<br/>first-seen order"]
    grouper["«component»<br/><b>Similarity Grouping & Matching</b><br/>leader / connected components,<br/>budget, indexes, Levenshtein"]
    typo["«component»<br/><b>Representative & Typo Analysis</b><br/>tie-break, line numbers,<br/>suggestions, certainty"]
    models["«component»<br/><b>Result Models</b><br/>WordScore, FuzzyScorerResult,<br/>WordGroup, ErrorEntry"]

    app -->|"static API"| static
    app -->|"IFuzzyScorer / DI"| instance
    app -->|"optional options"| options
    static --> normalizer
    instance --> normalizer
    normalizer -->|"words"| counter
    normalizer -->|"words"| grouper
    grouper -->|"groups"| typo
    counter -->|"WordScore"| models
    grouper -->|"WordScore (static)"| models
    typo -->|"FuzzyScorerResult"| models
```

## 2. Choosing an entry point

Use the static `WordScorer` API when you have raw text or pre-tokenized words and need counts
or groups. Use `IFuzzyScorer` when you need typo diagnostics (line numbers, suggestions, and
certainty) or want to inject the scorer through DI.

```mermaid
flowchart LR
    app["Host application / service"]

    use1["Exact word frequencies"] --> freq["WordScorer.GetWordFrequencies(text, options?, ct?)"]
    use2["Merged counts from raw text"] --> groupText["WordScorer.GroupSimilarWords(text, k or options, ct?)"]
    use3["Groups from pre-tokenized words"] --> groupWords["WordScorer.GroupWordsBySimilarity(words, k or options, ct)"]
    use4["Pairwise similarity check"] --> similar["WordScorer.AreWordsSimilar(a, b, k or options)"]
    use5["Typos, line numbers and suggestions"] --> score["IFuzzyScorer.ScoreAsync(text, sensitivity, ct)<br/>FuzzyScorer.Score / ScoreAsync(text, options, ct)"]

    app --> use1
    app --> use2
    app --> use3
    app --> use4
    app --> use5

    freq --> out1["IReadOnlyList of WordScore"]
    groupText --> out1
    groupWords --> out2["IReadOnlyList of string groups"]
    similar --> out3["bool"]
    score --> out4["FuzzyScorerResult"]
```

## 3. Usage: typo detection with IFuzzyScorer

This is the primary end-to-end path, including normalization, frequency/line indexing,
similarity grouping, representative selection, and result construction.

```mermaid
sequenceDiagram
    autonumber
    actor App as Host application
    participant FS as IFuzzyScorer / FuzzyScorer
    participant WS as WordScorer
    participant Idx as Candidate index

    App->>FS: ScoreAsync(text,<br/>sensitivity or options, ct)
    alt sensitivity overload
        FS->>FS: Validate 0.0-1.0<br/>map k = Round(sensitivity * 50)
    else options overload
        FS->>FS: options.Validate()
    end
    FS->>FS: ThrowIfCancellationRequested()
    Note over FS,WS: ScoreAsync runs Analyze on the thread pool,<br/>Score runs it synchronously
    FS->>WS: NormalizeAndExtractWordsWithLines(<br/>text, options, ct)
    Note over WS: Enforces input, word-count<br/>and word-length limits
    WS-->>FS: List of (word, 1-based line)
    FS->>FS: Build frequency and line maps
    FS->>WS: BuildSimilarityGroups(<br/>words, options, ct)
    opt GroupingMode.Leader with k > 0
        WS->>Idx: FindFirstMatch / Add
        Note over WS,Idx: k = 1-2: deletion index<br/>k = 3 (3000+ words): BK-tree<br/>otherwise: linear scan
        Idx-->>WS: Candidate group or none
    end
    Note over WS: ConnectedComponents compares distinct pairs directly<br/>Comparison budget: max 10,000,000 edit-distance computations
    WS-->>FS: Similarity groups
    FS->>FS: Select representative (tie-break)<br/>collect ErrorEntry items
    FS-->>App: FuzzyScorerResult<br/>(Task in ScoreAsync)
```

## 4. Usage: static WordScorer paths

The static API starts from raw text (`GroupSimilarWords`, `GetWordFrequencies`) or from an
already tokenized sequence (`GroupWordsBySimilarity`). The diagram shows the shared grouping
path for `GroupSimilarWords`.

```mermaid
sequenceDiagram
    autonumber
    actor App as Host application
    participant WS as WordScorer
    participant Norm as Normalizer
    participant Group as Grouping engine
    participant Match as Index / Levenshtein

    App->>WS: GroupSimilarWords(text,<br/>k or options, ct)
    WS->>WS: Validate options and limits
    WS->>Norm: NormalizeAndExtractWords(<br/>text, options, ct)
    Norm-->>WS: Words in first-seen order
    WS->>Group: BuildSimilarityGroups(<br/>words, options, ct)
    alt GroupingMode.Leader
        loop Each distinct word (case-insensitive)
            Group->>Match: Find first matching leader
            Match-->>Group: Match index or none
            Group->>Group: Join group or create leader
        end
    else GroupingMode.ConnectedComponents
        Group->>Match: Compare distinct pairs
        Group->>Group: Union similar words
    end
    Note over Group: Repeated occurrences reuse<br/>their group for free
    Group-->>WS: Groups including all occurrences
    WS-->>App: IReadOnlyList of WordScore<br/>(leader, count)
```

## Design notes

- **One engine, two façades.** `FuzzyScorer` reuses `WordScorer` for normalization and
  similarity grouping; it adds line tracking, representative selection, and typo reporting.
- **Deterministic and offline.** Unicode NFC normalization, ordinal-ignore-case comparisons,
  and Levenshtein distance require no models, external services, or configuration.
- **Safety by construction.** `FuzzyScorerOptions` can only tighten the hard limits on
  `WordScorer`; the comparison budget bounds grouping work; results are immutable.
- **Cancellation everywhere.** Long-running public paths accept a `CancellationToken`; the
  internal loops check it between words and lines.
- **Optional DI.** `FuzzyScorer` is stateless and implements `IFuzzyScorer`. Register it in
  the host's container with any lifetime (for example singleton) if you prefer injection over
  `new FuzzyScorer()`.
