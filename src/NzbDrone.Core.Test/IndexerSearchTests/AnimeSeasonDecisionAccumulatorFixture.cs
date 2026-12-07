using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.IndexerSearch;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Test.IndexerSearchTests
{
    [TestFixture]
    public class AnimeSeasonDecisionAccumulatorFixture
    {
        private static DownloadDecision Decision(string guid, int priority, params RejectionType[] rejections)
        {
            var remote = new RemoteEpisode
            {
                Release = new ReleaseInfo { Guid = guid, IndexerPriority = priority }
            };

            return new DownloadDecision(remote, rejections.Select(t => new DownloadRejection(DownloadRejectionReason.Unknown, "test", t)).ToArray());
        }

        [Test]
        public void should_keep_later_approved_release_in_original_position()
        {
            var accumulator = new AnimeSeasonDecisionAccumulator();
            var first = Decision("pack", 25, RejectionType.Permanent);
            var other = Decision("other", 25);
            var later = Decision("pack", 25);
            accumulator.AddRange(new[] { first, other });
            accumulator.GetDecisions().Should().Equal(other);
            accumulator.AddRange(new[] { later });
            accumulator.GetDecisions().Should().Equal(later, other);
        }

        [Test]
        public void should_not_replace_approved_release_with_later_rejected_copy()
        {
            var accumulator = new AnimeSeasonDecisionAccumulator();
            var accepted = Decision("pack", 25);
            accumulator.AddRange(new[] { accepted });
            accumulator.AddRange(new[] { Decision("pack", 1, RejectionType.Permanent) });
            accumulator.GetDecisions().Should().Equal(accepted);
        }

        [Test]
        public void should_keep_rejected_winner_keys_for_later_temporary_candidates()
        {
            var accumulator = new AnimeSeasonDecisionAccumulator();
            accumulator.AddRange(new[] { Decision("pack", 25, RejectionType.Permanent) });
            accumulator.AddRange(new[] { Decision("pack", 1, RejectionType.Temporary, RejectionType.Temporary) });
            accumulator.GetDecisions().Should().BeEmpty();
            accumulator.AddRange(new[] { Decision("pack", 25, RejectionType.Temporary) });
            accumulator.GetDecisions().Should().BeEmpty();
            var preferred = Decision("pack", 10, RejectionType.Temporary);
            accumulator.AddRange(new[] { preferred });
            accumulator.GetDecisions().Should().Equal(preferred);
            accumulator.AddRange(new[] { Decision("pack", 1, RejectionType.Permanent) });
            accumulator.GetDecisions().Should().BeEmpty();
        }

        [Test]
        public void should_match_existing_deduplication_then_filtering_across_batches()
        {
            var accumulator = new AnimeSeasonDecisionAccumulator();
            var batches = new List<DownloadDecision[]>
            {
                new[] { Decision("pack", 25, RejectionType.Permanent), Decision("a", 25), Decision(null, 25, RejectionType.Temporary), Decision(string.Empty, 25), Decision("A", 25) },
                new[] { Decision("a", 25), Decision("pack", 25), Decision(null, 10, RejectionType.Temporary), Decision("pending", 25, RejectionType.Temporary) },
                new[] { Decision("pending", 1, RejectionType.Permanent, RejectionType.Temporary), Decision("a", 5), Decision("reject", 25, RejectionType.Permanent) }
            };

            foreach (var batch in batches)
            {
                accumulator.AddRange(batch);
            }

            var expected = batches.SelectMany(b => b)
                .GroupBy(d => d.RemoteEpisode.Release.Guid)
                .Select(g => g.OrderBy(d => d.Rejections.Count()).ThenBy(d => d.RemoteEpisode.Release.IndexerPriority).First())
                .Where(d => !d.Rejected)
                .ToList();

            accumulator.GetDecisions().Should().Equal(expected);
        }
    }
}
