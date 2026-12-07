using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.Download
{
    [TestFixture]
    public class DownloadImportCompletionFixture : CoreTest
    {
        private static LocalEpisode GivenLocalEpisode(int episodeCount)
        {
            return new LocalEpisode
            {
                Episodes = Enumerable.Range(1, episodeCount).Select(id => new Episode { Id = id }).ToList()
            };
        }

        private static ImportResult GivenImported(int episodeCount)
        {
            return new ImportResult(new ImportDecision(GivenLocalEpisode(episodeCount)), new EpisodeFile());
        }

        private static ImportResult GivenRejected(int episodeCount)
        {
            return new ImportResult(new ImportDecision(GivenLocalEpisode(episodeCount), new ImportRejection(ImportRejectionReason.Unknown, "Rejected!")), "Rejected!");
        }

        private static ImportResult GivenSkipped(int episodeCount)
        {
            return new ImportResult(new ImportDecision(GivenLocalEpisode(episodeCount)), "Skipped!");
        }

        [Test]
        public void should_return_false_when_none_expected_and_nothing_was_imported()
        {
            DownloadImportCompletion.AllEpisodesImported(new List<ImportResult>(), 0).Should().BeFalse();
        }

        [Test]
        public void should_return_true_when_none_expected_and_one_episode_was_imported()
        {
            var importResults = new List<ImportResult> { GivenImported(1) };

            DownloadImportCompletion.AllEpisodesImported(importResults, 0).Should().BeTrue();
        }

        [Test]
        public void should_return_true_when_two_expected_and_two_results_with_one_episode_each_were_imported()
        {
            var importResults = new List<ImportResult> { GivenImported(1), GivenImported(1) };

            DownloadImportCompletion.AllEpisodesImported(importResults, 2).Should().BeTrue();
        }

        [Test]
        public void should_return_true_when_two_expected_and_one_result_with_two_episodes_was_imported()
        {
            var importResults = new List<ImportResult> { GivenImported(2) };

            DownloadImportCompletion.AllEpisodesImported(importResults, 2).Should().BeTrue();
        }

        [Test]
        public void should_return_false_when_two_expected_and_one_episode_was_imported()
        {
            var importResults = new List<ImportResult> { GivenImported(1) };

            DownloadImportCompletion.AllEpisodesImported(importResults, 2).Should().BeFalse();
        }

        [Test]
        public void should_not_count_episodes_of_rejected_results()
        {
            var importResults = new List<ImportResult> { GivenImported(1), GivenRejected(1) };

            importResults.Last().Result.Should().Be(ImportResultType.Rejected);
            DownloadImportCompletion.AllEpisodesImported(importResults, 2).Should().BeFalse();
        }

        [Test]
        public void should_not_count_episodes_of_skipped_results()
        {
            var importResults = new List<ImportResult> { GivenImported(1), GivenSkipped(1) };

            importResults.Last().Result.Should().Be(ImportResultType.Skipped);
            DownloadImportCompletion.AllEpisodesImported(importResults, 2).Should().BeFalse();
        }
    }
}
