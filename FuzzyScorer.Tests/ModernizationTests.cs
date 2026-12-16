using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FuzzyScorer;
using Xunit;

namespace FuzzyScorer.Tests
{
    /// <summary>
    /// Regression and coverage tests for the .NET 11 / C# 15 modernization:
    /// source-generated regex tokenization, UTF-16 validation, ordered counting,
    /// and line-number deduplication in async scoring.
    /// </summary>
    public class ModernizationTests
    {
        #region Tokenization

        [Fact]
        public void TokenizeLine_ConsecutiveSeparatorsAndUnicodeWhitespace_SplitCorrectly()
        {
            var words = WordScorer.TokenizeLine("  alpha,,,beta\u00A0gamma;;;  ", WordScorer.MaxWordLength, stripEdgeHyphens: true);

            string[] expected = { "alpha", "beta", "gamma" };
            Assert.Equal(expected, words);
        }

        [Fact]
        public void TokenizeLine_ApostrophesRemovedBeforeEdgeHyphensTrimmed()
        {
            var words = WordScorer.TokenizeLine("--'-a --'---", WordScorer.MaxWordLength, stripEdgeHyphens: true);

            string[] expected = { "a" };
            Assert.Equal(expected, words);
        }

        [Fact]
        public void TokenizeLine_ApostrophesOnlyToken_IsDropped()
        {
            var words = WordScorer.TokenizeLine("''' \u2019\u2019", WordScorer.MaxWordLength, stripEdgeHyphens: true);

            Assert.Empty(words);
        }

        [Fact]
        public void TokenizeLine_ApostrophesWithinMaxLength_AreRemovedBeforeLengthCheck()
        {
            string expected = new('a', WordScorer.MaxWordLength);
            string raw = string.Join("'", Enumerable.Repeat("a", WordScorer.MaxWordLength));

            var words = WordScorer.TokenizeLine(raw, WordScorer.MaxWordLength, stripEdgeHyphens: true);

            Assert.Equal(expected, Assert.Single(words));
        }

        [Fact]
        public void TokenizeLine_ExactMaxLength_IsKeptAndLongerIsDropped()
        {
            string kept = new('a', WordScorer.MaxWordLength);
            string dropped = new('a', WordScorer.MaxWordLength + 1);

            var words = WordScorer.TokenizeLine($"{kept} {dropped}", WordScorer.MaxWordLength, stripEdgeHyphens: true);

            Assert.Equal(kept, Assert.Single(words));
        }

        [Fact]
        public void TokenizeLine_LongTokenWithApostrophesAndEdgeHyphens_UsesPooledBuffer()
        {
            string letters = new('b', WordScorer.MaxWordLength);
            string raw = new string('-', 300) + letters + new string('\'', 300);

            var words = WordScorer.TokenizeLine(raw, WordScorer.MaxWordLength, stripEdgeHyphens: true);

            Assert.Equal(letters, Assert.Single(words));
        }

        [Fact]
        public void TokenizeLine_StripEdgeHyphensDisabled_KeepsEdgeHyphens()
        {
            var words = WordScorer.TokenizeLine("--foo--", WordScorer.MaxWordLength, stripEdgeHyphens: false);

            string[] expected = { "--foo--" };
            Assert.Equal(expected, words);
        }

        [Fact]
        public void WordNormalizationRegex_GeneratedPattern_MatchesSeparators()
        {
            var regex = WordScorer.WordNormalizationRegex();

            Assert.Matches(regex, "hello,world");
            Assert.DoesNotMatch(regex, "don't-stop");
        }

        #endregion

        #region Unicode normalization

        [Fact]
        public void NormalizeUnicode_InvalidSurrogate_ReturnsOriginalText()
        {
            string invalid = "ok\uD800";

            Assert.Equal(invalid, WordScorer.NormalizeUnicode(invalid));
            Assert.Equal(invalid, WordScorer.NormalizeUnicode(invalid, ignoreDiacritics: true));
        }

        [Fact]
        public void NormalizeUnicode_ValidInput_ComposesAndRemovesDiacritics()
        {
            string decomposed = "cafe\u0301";

            Assert.Equal("caf\u00E9", WordScorer.NormalizeUnicode(decomposed));
            Assert.Equal("cafe", WordScorer.NormalizeUnicode(decomposed, ignoreDiacritics: true));
        }

        #endregion

        #region Ordered word counting

        [Fact]
        public void CountWords_PreservesFirstSeenOrderAndCaseInsensitiveCounts()
        {
            var counts = WordScorer.CountWords("Beta alpha BETA gamma alpha", CancellationToken.None);

            Assert.Collection(
                counts,
                entry =>
                {
                    Assert.Equal("Beta", entry.Key);
                    Assert.Equal(2, entry.Value);
                },
                entry =>
                {
                    Assert.Equal("alpha", entry.Key);
                    Assert.Equal(2, entry.Value);
                },
                entry =>
                {
                    Assert.Equal("gamma", entry.Key);
                    Assert.Equal(1, entry.Value);
                });
        }

        [Fact]
        public void GetWordFrequencies_PreservesFirstSeenOrder()
        {
            var frequencies = WordScorer.GetWordFrequencies("gamma beta GAMMA alpha");

            string[] expectedTexts = { "gamma", "beta", "alpha" };
            int[] expectedCounts = { 2, 1, 1 };
            Assert.Equal(expectedTexts, frequencies.Select(entry => entry.Text));
            Assert.Equal(expectedCounts, frequencies.Select(entry => entry.Count));
        }

        #endregion

        #region Async scoring

        [Fact]
        public async Task ScoreAsync_RepeatedErrorLines_AreDeduplicatedAndOrdered()
        {
            var scorer = new FuzzyScorer();

            var result = await scorer.ScoreAsync(
                "hello hello hello\nhelo helo\nhelo",
                new FuzzyScorerOptions { MaxEditDistance = 1 });

            var error = Assert.Single(result.Errors);
            Assert.Equal("helo", error.Text);
            Assert.Equal(3, error.Occurrences);
            int[] expectedLines = { 2, 3 };
            Assert.Equal(expectedLines, error.LineNumbers);
        }

        [Fact]
        public async Task ScoreAsync_OptionsOverload_MatchesSynchronousScore()
        {
            var scorer = new FuzzyScorer();
            var options = new FuzzyScorerOptions { MaxEditDistance = 1 };

            var syncResult = scorer.Score("apple apple aple", options);
            var asyncResult = await scorer.ScoreAsync("apple apple aple", options);

            Assert.Equal(syncResult.TotalWords, asyncResult.TotalWords);
            Assert.Equal(syncResult.UniqueGroups, asyncResult.UniqueGroups);
            var syncError = Assert.Single(syncResult.Errors);
            var asyncError = Assert.Single(asyncResult.Errors);
            Assert.Equal(syncError.Text, asyncError.Text);
            Assert.Equal(syncError.Occurrences, asyncError.Occurrences);
        }

        #endregion
    }
}
