using System.Collections.Generic;
using FluentAssertions;
using Microsoft.AspNetCore.Http.HttpResults;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;
using Sonarr.Api.V5.Episodes;

namespace NzbDrone.Api.Test.v5.Episodes
{
    [TestFixture]
    public class EpisodeControllerFixture : TestBase<EpisodeController>
    {
        private Episode _episode;

        [SetUp]
        public void Setup()
        {
            _episode = new Episode
            {
                Id = 1,
                SeriesId = 1,
                EpisodeFileId = 2,
                EpisodeFile = new LazyLoaded<EpisodeFile>(null),
                Series = new Series { Id = 1 }
            };
        }

        [Test]
        public void should_return_episodes_without_file_when_episode_file_was_deleted()
        {
            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(1))
                  .Returns(new List<Episode> { _episode });

            var result = Subject.GetEpisodes(1, null, new List<int>(), null, new[] { EpisodeSubresource.EpisodeFile });

            var episodes = result.Result.Should().BeOfType<Ok<List<EpisodeResource>>>().Subject.Value;
            episodes.Should().ContainSingle().Which.EpisodeFile.Should().BeNull();
        }

        [Test]
        public void should_return_episode_without_file_when_episode_file_was_deleted()
        {
            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisode(1))
                  .Returns(_episode);

            var result = Subject.GetResourceByIdWithErrorHandler(1);

            result.Result.Should().BeOfType<Ok<EpisodeResource>>().Subject.Value.EpisodeFile.Should().BeNull();
        }

        [Test]
        public void should_return_additional_file_ids_and_missing_languages()
        {
            var episodes = new List<Episode> { _episode };

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(1))
                  .Returns(episodes);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.GetSeries(1))
                  .Returns(_episode.Series);

            Mocker.GetMock<ILanguageSlotService>()
                  .Setup(s => s.GetAdditionalEpisodeFileIds(1))
                  .Returns(new Dictionary<int, List<int>> { { 1, new List<int> { 3 } } });

            Mocker.GetMock<ILanguageSlotStatusService>()
                  .Setup(s => s.GetStatus(_episode.Series, episodes))
                  .Returns(new Dictionary<int, LanguageSlotStatus> { { 1, new LanguageSlotStatus { EpisodeId = 1, Missing = new List<Language> { Language.Danish } } } });

            var result = Subject.GetEpisodes(1, null, new List<int>(), null, new EpisodeSubresource[0]);

            var resource = result.Result.Should().BeOfType<Ok<List<EpisodeResource>>>().Subject.Value.Should().ContainSingle().Subject;
            resource.AdditionalEpisodeFileIds.Should().Equal(3);
            resource.MissingLanguages.Should().Equal(Language.Danish);
        }
    }
}
