# FuzzyScorer Project Structure & Architecture

This file documents the project structure and architectural patterns for the `FuzzyScorer` project. All agents MUST strictly follow this structure.

## Project Structure

```text
./
├── FuzzyScorer.slnx             # Solution file
├── AI_RULES.md                  # Project-specific AI guidelines and standards
├── AGENTS.md                    # AI agent development guide
├── STRUCTURE.md                 # This file
├── README.md                    # Project documentation
├── README.pl.md                 # Polish documentation
├── ARCHITECTURE.md              # Architecture and usage diagrams (English)
├── ARCHITECTURE.pl.md           # Architecture and usage diagrams (Polish)
├── CHANGELOG.md                 # Release history
├── SECURITY.md                  # Security policy and threat model
├── DEVELOPMENT.md               # Development notes and guidelines
├── nuget.config                 # NuGet configuration (default nuget.org source)
├── pack.ps1                     # Script to build and pack NuGet package
├── nupkgs/                      # Output directory for built .nupkg files
├── FuzzyScorer/                 # Source code directory
│   ├── FuzzyScorer.csproj       # .NET 11.0 project file
│   ├── WordScorer.cs            # Static word frequency and similarity API
│   ├── WordScore.cs             # Data model for word analysis (immutable)
│   ├── IFuzzyScorer.cs          # Interface for async fuzzy scoring
│   ├── FuzzyScorer.cs           # Instance implementation of IFuzzyScorer
│   ├── FuzzyScorerOptions.cs    # Options + validation
│   ├── TieBreakMode.cs          # Representative tie-break options
│   ├── GroupingMode.cs          # Leader vs connected components
│   ├── FuzzyScorerResult.cs     # Result model (sizes, distance, groups, errors)
│   ├── ErrorEntry.cs            # Error entry model (text, count, lines, suggestion)
│   └── WordGroup.cs             # Group model (representative, members, count)
├── FuzzyScorer.Tests/           # Unit test project (xUnit)
    ├── FuzzyScorer.Tests.csproj
    ├── ScoringTests.cs          # Unit tests for scoring logic
    ├── CorrectnessTests.cs      # Normalization, validation, tie-break regressions
    ├── GroupingEquivalenceTests.cs  # Differential tests vs reference implementation
    └── OptionsTests.cs          # Options, result enrichments, naming aliases
└── benchmarks/                  # Performance suite (BenchmarkDotNet)
    ├── RESULTS.md               # Recorded before/after measurements
    └── FuzzyScorer.Benchmarks/  # Benchmark project
```

## Architecture & Guidelines

### 1. Directory Strictness
- **DO NOT** create new top-level folders without explicit user permission.
  (`benchmarks/` is approved; keep benchmark code there.)
- All core logic should reside within the `FuzzyScorer/` subdirectory.
- If the project grows, follow standard .NET conventions (e.g., `Services/`, `Models/`, `Interfaces/`) within the `FuzzyScorer/` directory.

### 2. Implementation Pattern
- **Current State**: A library providing word frequency analysis, fuzzy similarity grouping, and async error detection.
- **Data Models**: Use simple immutable POCOs like `WordScore`, `FuzzyScorerResult`, `ErrorEntry`, and `WordGroup`.
- **Methods**: Static API on `WordScorer` for basic operations; instance API via `IFuzzyScorer` for async analysis with typo detection and DI support.
- **Options**: `FuzzyScorerOptions` carries edit distance, limits (stricter only), `MinWordLengthForFuzzy`, `IgnoreDiacritics`, `StripEdgeHyphens`, `TieBreak`, and `Grouping`.

### 3. Namespace Convention
- Use the base namespace `FuzzyScorer` for all files within the main project directory.
- Subdirectories should correspond to sub-namespaces (e.g., `FuzzyScorer.Models`).

### 4. Technical Stack
- Targeted for **.NET 11.0**.
- Uses **C# 15** features.
- Nullability is enabled; follow strict null safety.

## Security-Related Features

### Input Limits and Validation
The `WordScorer` class enforces security limits to prevent DoS attacks:
- **MaxWordsPerText**: 10,000 words max
- **MaxWordLength**: 256 characters per word
- **MaxEditDistanceLimit**: 50 for Levenshtein distance
- **MaxSimilarityComparisons**: 10,000,000 distance computations (distinct words only)
- Options may lower these limits but never exceed them.

### Result Model
- `FuzzyScorerResult` exposes `TotalWords`, `UniqueGroups`, `MaxEditDistance`, `WordGroups`, and `Errors`.
- `ErrorEntry` exposes `Text`, `Occurrences`, `LineNumbers`, `SuggestedText`, and `IsCertain`.
- `WordGroup` exposes `Representative`, distinct `Members`, and total `Count`.
- The 2.2.0 names remain as `[Obsolete]` aliases.

### Grouping Performance
- Distinct words are compared with group leaders once; repeated occurrences are free.
- Thresholds 1–2: deletion-variant index (hash-keyed, candidates verified).
- Threshold 3: BK-tree with subtree length pruning for inputs ≥ 3,000 words.
- Larger thresholds: linear scan with an early exit on the first match.
- Measurements and methodology: `benchmarks/RESULTS.md`.

### Normalization
Input text is automatically normalized via `NormalizeAndExtractWords()` method:
- Normalizes Unicode to form C (canonical composition)
- Replaces punctuation and control characters with spaces (preserves letters, digits, apostrophes, hyphens)
- Splits on any Unicode whitespace; removes apostrophes and trims edge hyphens
- Trims and validates individual words
- Throws `ArgumentException` if limits are exceeded

### Cancellation Support
All public methods accept `CancellationToken` for controlled operation cancellation in long-running scenarios.

### Immutable WordScore
`WordScore` class properties are read-only after construction with parameter validation:
- `Text` cannot be null
- `Score` cannot be negative
