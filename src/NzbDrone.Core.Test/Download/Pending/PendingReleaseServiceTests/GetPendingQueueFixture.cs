using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Jobs;
using NzbDrone.Core.Lifecycle;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles;
using NzbDrone.Core.Profiles.Delay;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.Download.Pending.PendingReleaseServiceTests
{
    [TestFixture]
    public class GetPendingQueueFixture : CoreTest<PendingReleaseService>
    {
        private List<PendingRelease> _pending;
        private Series _series;
        private List<Episode> _episodes;
        private CustomFormat _customFormat;

        [SetUp]
        public void Setup()
        {
            _pending = new List<PendingRelease>();

            _customFormat = new CustomFormat("Preferred") { Id = 1 };

            _series = Builder<Series>.CreateNew()
                                     .With(s => s.Id = 1)
                                     .With(s => s.QualityProfile = new QualityProfile
                                     {
                                         Items = Qualities.QualityFixture.GetDefaultQualities(),
                                         FormatItems = new List<ProfileFormatItem>
                                         {
                                             new() { Format = _customFormat, Score = 100 }
                                         }
                                     })
                                     .Build();

            _episodes = Builder<Episode>.CreateListOfSize(2)
                                        .All()
                                        .With(e => e.SeriesId = _series.Id)
                                        .With(e => e.SeasonNumber = 1)
                                        .Build()
                                        .ToList();

            Mocker.GetMock<IPendingReleaseRepository>()
                  .Setup(s => s.All())
                  .Returns(_pending);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.GetSeries(It.IsAny<IEnumerable<int>>()))
                  .Returns(new List<Series> { _series });

            Mocker.GetMock<IParsingService>()
                  .Setup(s => s.Map(It.IsAny<ParsedEpisodeInfo>(), It.IsAny<Series>()))
                  .Returns<ParsedEpisodeInfo, Series>((p, _) => new RemoteEpisode
                  {
                      Episodes = _episodes.Where(e => p.EpisodeNumbers.Contains(e.EpisodeNumber)).ToList()
                  });

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<RemoteEpisode>(), It.IsAny<long>()))
                  .Returns<RemoteEpisode, long>((r, _) => r.Release.Title.Contains("Preferred")
                      ? new List<CustomFormat> { _customFormat }
                      : new List<CustomFormat>());

            Mocker.GetMock<IDelayProfileService>()
                  .Setup(s => s.AllForTags(It.IsAny<HashSet<int>>()))
                  .Returns(new List<DelayProfile> { new() { TorrentDelay = 60, PreferredProtocol = DownloadProtocol.Torrent } });

            Mocker.GetMock<IDelayProfileService>()
                  .Setup(s => s.BestForTags(It.IsAny<HashSet<int>>()))
                  .Returns(new DelayProfile { TorrentDelay = 60, PreferredProtocol = DownloadProtocol.Torrent });

            Mocker.GetMock<ITaskManager>()
                  .Setup(s => s.GetNextExecution(It.IsAny<Type>()))
                  .Returns(DateTime.UtcNow.AddMinutes(15));
        }

        private void AddPending(int id, string title, int[] episodes, Quality quality, PendingReleaseReason reason = PendingReleaseReason.Delay)
        {
            _pending.Add(new PendingRelease
            {
                Id = id,
                SeriesId = _series.Id,
                Title = title,
                Reason = reason,
                ParsedEpisodeInfo = new ParsedEpisodeInfo
                {
                    SeriesTitle = _series.Title,
                    SeasonNumbers = [1],
                    EpisodeNumbers = episodes,
                    Quality = new QualityModel(quality)
                },
                Release = new ReleaseInfo
                {
                    Title = title,
                    DownloadProtocol = DownloadProtocol.Torrent,
                    PublishDate = DateTime.UtcNow
                }
            });
        }

        private List<Queue.Queue> GetPendingQueue()
        {
            Subject.Handle(new ApplicationStartedEvent());

            return Subject.GetPendingQueue();
        }

        [Test]
        public void should_return_one_item_for_multiple_pending_releases_of_the_same_episode()
        {
            AddPending(1, "Series.Title.S01E01.720p.WEB-DL-Group1", [1], Quality.WEBDL720p);
            AddPending(2, "Series.Title.S01E01.720p.WEB-DL-Group2", [1], Quality.WEBDL720p);
            AddPending(3, "Series.Title.S01E01.720p.WEB-DL-Group3", [1], Quality.WEBDL720p);

            GetPendingQueue().Should().HaveCount(1);
        }

        [Test]
        public void should_return_highest_quality_release_for_episode()
        {
            AddPending(1, "Series.Title.S01E01.720p.WEB-DL-Group", [1], Quality.WEBDL720p);
            AddPending(2, "Series.Title.S01E01.1080p.WEB-DL-Group", [1], Quality.WEBDL1080p);

            GetPendingQueue().Should().ContainSingle()
                .Which.Title.Should().Be("Series.Title.S01E01.1080p.WEB-DL-Group");
        }

        [Test]
        public void should_return_highest_custom_format_score_release_when_quality_is_equal()
        {
            AddPending(1, "Series.Title.S01E01.720p.WEB-DL-Group", [1], Quality.WEBDL720p);
            AddPending(2, "Series.Title.S01E01.720p.WEB-DL-Preferred", [1], Quality.WEBDL720p);
            AddPending(3, "Series.Title.S01E01.720p.WEB-DL-Other", [1], Quality.WEBDL720p);

            GetPendingQueue().Should().ContainSingle()
                .Which.Title.Should().Be("Series.Title.S01E01.720p.WEB-DL-Preferred");
        }

        [Test]
        public void should_return_one_item_per_episode_group()
        {
            AddPending(1, "Series.Title.S01E01.720p.WEB-DL-Group", [1], Quality.WEBDL720p);
            AddPending(2, "Series.Title.S01E01.720p.WEB-DL-Other", [1], Quality.WEBDL720p);
            AddPending(3, "Series.Title.S01E01E02.720p.WEB-DL-Group", [1, 2], Quality.WEBDL720p);
            AddPending(4, "Series.Title.S01E01E02.720p.WEB-DL-Other", [1, 2], Quality.WEBDL720p);

            GetPendingQueue().Should().HaveCount(2);
        }

        [Test]
        public void should_not_return_fallback_releases()
        {
            AddPending(1, "Series.Title.S01E01.720p.WEB-DL-Group", [1], Quality.WEBDL720p, PendingReleaseReason.Fallback);

            GetPendingQueue().Should().BeEmpty();
        }
    }
}
