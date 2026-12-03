using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.EpisodeServiceTests
{
    [TestFixture]
    public class LanguageSlotLinkFixture : CoreTest<EpisodeService>
    {
        private Series _series;
        private Episode _episode;
        private EpisodeFile _newFile;

        [SetUp]
        public void Setup()
        {
            _series = new Series
            {
                Id = 1,
                WantedLanguages = new List<Language> { Language.English, Language.Danish }
            };

            _episode = new Episode { Id = 10, SeriesId = 1, EpisodeFileId = 0 };

            _newFile = new EpisodeFile
            {
                Id = 2,
                SeriesId = 1,
                RelativePath = "Season 1/S01E01 [DA].mkv",
                Series = new LazyLoaded<Series>(_series),
                Episodes = new LazyLoaded<List<Episode>>(new List<Episode> { _episode })
            };

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeFileId(It.IsAny<int>()))
                  .Returns(new List<AdditionalEpisodeFile>());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeIds(It.IsAny<List<int>>()))
                  .Returns(new List<AdditionalEpisodeFile>());
        }

        private void GivenCurrentPrimaryFile(int fileId)
        {
            Mocker.GetMock<IEpisodeRepository>()
                  .Setup(s => s.Get(It.IsAny<IEnumerable<int>>()))
                  .Returns(new List<Episode> { new() { Id = _episode.Id, SeriesId = 1, EpisodeFileId = fileId } });
        }

        [Test]
        public void should_link_as_additional_file_when_episode_already_has_a_primary_file()
        {
            GivenCurrentPrimaryFile(1);

            Subject.Handle(new EpisodeFileAddedEvent(_newFile));

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Verify(s => s.Insert(It.Is<AdditionalEpisodeFile>(l => l.EpisodeId == 10 && l.EpisodeFileId == 2 && l.SeriesId == 1)), Times.Once());

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.SetFileId(It.IsAny<Episode>(), It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_set_primary_file_when_episode_has_no_file()
        {
            GivenCurrentPrimaryFile(0);

            Subject.Handle(new EpisodeFileAddedEvent(_newFile));

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.SetFileId(It.Is<Episode>(e => e.Id == 10), 2), Times.Once());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Verify(s => s.Insert(It.IsAny<AdditionalEpisodeFile>()), Times.Never());
        }

        [Test]
        public void should_replace_primary_file_when_series_has_a_single_wanted_language()
        {
            _series.WantedLanguages = new List<Language> { Language.English };
            GivenCurrentPrimaryFile(1);

            Subject.Handle(new EpisodeFileAddedEvent(_newFile));

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.SetFileId(It.Is<Episode>(e => e.Id == 10), 2), Times.Once());

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.Get(It.IsAny<IEnumerable<int>>()), Times.Never());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Verify(s => s.Insert(It.IsAny<AdditionalEpisodeFile>()), Times.Never());
        }

        [Test]
        public void should_promote_additional_file_when_primary_file_is_deleted()
        {
            var primary = new EpisodeFile { Id = 1, SeriesId = 1 };
            var episode = new Episode { Id = 10, SeriesId = 1, EpisodeFileId = 1 };
            var link = new AdditionalEpisodeFile { Id = 5, SeriesId = 1, EpisodeId = 10, EpisodeFileId = 2 };

            Mocker.GetMock<IEpisodeRepository>()
                  .Setup(s => s.GetEpisodeByFileId(1))
                  .Returns(new List<Episode> { episode });

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeIds(It.Is<List<int>>(ids => ids.Contains(10))))
                  .Returns(new List<AdditionalEpisodeFile> { link });

            Subject.Handle(new EpisodeFileDeletedEvent(primary, DeleteMediaFileReason.Upgrade));

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.SetFileId(episode, 2), Times.Once());

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.ClearFileId(It.IsAny<Episode>(), It.IsAny<bool>()), Times.Never());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Verify(s => s.Delete(link), Times.Once());
        }

        [Test]
        public void should_remove_links_when_additional_file_is_deleted()
        {
            var additional = new EpisodeFile { Id = 2, SeriesId = 1 };
            var links = new List<AdditionalEpisodeFile> { new() { Id = 5, SeriesId = 1, EpisodeId = 10, EpisodeFileId = 2 } };

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeFileId(2))
                  .Returns(links);

            Mocker.GetMock<IEpisodeRepository>()
                  .Setup(s => s.GetEpisodeByFileId(2))
                  .Returns(new List<Episode>());

            Subject.Handle(new EpisodeFileDeletedEvent(additional, DeleteMediaFileReason.Manual));

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Verify(s => s.DeleteMany(links), Times.Once());

            Mocker.GetMock<IEpisodeRepository>()
                  .Verify(s => s.ClearFileId(It.IsAny<Episode>(), It.IsAny<bool>()), Times.Never());
        }

        [Test]
        public void should_include_episodes_linked_as_additional_file_when_getting_episodes_by_file()
        {
            Mocker.GetMock<IEpisodeRepository>()
                  .Setup(s => s.GetEpisodeByFileId(2))
                  .Returns(new List<Episode>());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeFileId(2))
                  .Returns(new List<AdditionalEpisodeFile> { new() { EpisodeId = 10, EpisodeFileId = 2 } });

            Mocker.GetMock<IEpisodeRepository>()
                  .Setup(s => s.Get(It.Is<IEnumerable<int>>(ids => ids.Contains(10))))
                  .Returns(new List<Episode> { _episode });

            Subject.GetEpisodesByFileId(2).Should().ContainSingle(e => e.Id == 10);
        }
    }
}
