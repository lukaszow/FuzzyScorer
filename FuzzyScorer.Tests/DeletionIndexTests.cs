using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using FuzzyScorer;
using Xunit;

namespace FuzzyScorer.Tests
{
    /// <summary>
    /// Regression and performance coverage for the deletion-variant index used by
    /// similarity grouping for edit distances 1 and 2.
    /// </summary>
    public class DeletionIndexTests
    {
        [Fact]
        public void TwoEdits_MatchesThroughSharedVariant()
        {
            var words = new[] { "abcdef", "aXcdYf", "abXcdYfZ" };

            var groups = WordScorer.BuildSimilarityGroups(words, 2, CancellationToken.None);

            Assert.Equal(2, groups.Count);
            Assert.Equal(2, groups[0].Count);
            Assert.Equal("abcdef", groups[0][0]);
            Assert.Equal("aXcdYf", groups[0][1]);
            Assert.Equal("abXcdYfZ", Assert.Single(groups[1]));
        }

        [Fact]
        public void SharedVariants_ReturnEarliestMatchingGroup()
        {
            // "cart" and "chat" are distance 2 apart, so they start separate groups.
            // "cat" is one edit from both and shares the same deletion variant with both.
            var words = new[] { "cart", "chat", "cat" };

            var groups = WordScorer.BuildSimilarityGroups(words, 1, CancellationToken.None);

            Assert.Equal(2, groups.Count);
            Assert.Equal(2, groups[0].Count);
            Assert.Equal("cart", groups[0][0]);
            Assert.Equal("cat", groups[0][1]);
            Assert.Equal("chat", Assert.Single(groups[1]));
        }

        [Fact]
        public void SharedVariants_AreDeduplicatedBeforeCountingBudget()
        {
            // Two distinct deletion variants ("aba" and "bab") lead to the same
            // non-matching candidate. It may consume only one comparison.
            var words = new[] { "abab", "baba" };

            var groups = WordScorer.BuildSimilarityGroups(
                words,
                1,
                comparisonLimit: 1,
                CancellationToken.None);

            Assert.Equal(2, groups.Count);
            Assert.Equal("abab", Assert.Single(groups[0]));
            Assert.Equal("baba", Assert.Single(groups[1]));
        }

        [Fact]
        public void ComparisonBudget_IsStillEnforcedByDeletionIndex()
        {
            var words = new[] { "abab", "baba" };

            var ex = Assert.Throws<ArgumentException>(() =>
                WordScorer.BuildSimilarityGroups(
                    words,
                    1,
                    comparisonLimit: 0,
                    CancellationToken.None));

            Assert.Contains("comparisons", ex.Message);
        }

        [Fact]
        public void RepeatedCharacters_ProduceCorrectGroups()
        {
            var words = new[] { "aaaa", "aaba", "bbbb", "aaaa" };

            var groups = WordScorer.BuildSimilarityGroups(words, 1, CancellationToken.None);

            Assert.Equal(2, groups.Count);
            Assert.Equal(3, groups[0].Count);
            Assert.Equal("aaaa", groups[0][0]);
            Assert.Equal("aaba", groups[0][1]);
            Assert.Equal("aaaa", groups[0][2]);
            Assert.Equal("bbbb", Assert.Single(groups[1]));
        }

        [Fact]
        public void LongWords_UsePooledHashBuffersAndStillGroup()
        {
            string baseWord = new('a', 600);
            string nearWord = new string('a', 598) + "bc";
            string farWord = new('z', 600);

            var groups = WordScorer.GroupWordsBySimilarity(
                new[] { baseWord, nearWord, farWord },
                2,
                CancellationToken.None);

            Assert.Equal(2, groups.Count);
            Assert.Equal(2, groups[0].Count);
            Assert.Equal(baseWord, groups[0][0]);
            Assert.Equal(nearWord, groups[0][1]);
            Assert.Equal(farWord, Assert.Single(groups[1]));
        }

        [Fact]
        public void Performance_TenThousandWordsAtDistanceTwo_StaysWithinBudget()
        {
            string[] words = CreateUniqueWords(10_000, seed: 42);

            // Warm up JIT and the owning type before measuring.
            WordScorer.BuildSimilarityGroups(words, 2, CancellationToken.None);

            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var stopwatch = Stopwatch.StartNew();

            var groups = WordScorer.BuildSimilarityGroups(words, 2, CancellationToken.None);

            stopwatch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            Assert.Equal(10_000, groups.Sum(group => group.Count));
            Assert.True(
                stopwatch.ElapsedMilliseconds < 500,
                $"Grouping took {stopwatch.ElapsedMilliseconds} ms, expected less than 500 ms.");
            Assert.True(
                allocated < 20_000_000,
                $"Grouping allocated {allocated} bytes, expected less than 20,000,000 bytes.");
        }

        private static string[] CreateUniqueWords(int wordCount, int seed)
        {
            string[] syllables =
            {
                "ka", "lo", "mi", "ra", "te", "su", "no", "vi", "pe", "da",
                "zu", "ri", "mo", "la", "ne", "po", "ta", "si", "gu", "be",
            };

            var random = new Random(seed);
            var words = new HashSet<string>(StringComparer.Ordinal);
            var builder = new StringBuilder();

            while (words.Count < wordCount)
            {
                builder.Clear();
                int syllableCount = 2 + random.Next(4);
                for (int i = 0; i < syllableCount; i++)
                    builder.Append(syllables[random.Next(syllables.Length)]);

                words.Add(builder.ToString());
            }

            return words.ToArray();
        }
    }
}
