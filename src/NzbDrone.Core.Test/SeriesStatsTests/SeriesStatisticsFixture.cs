using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.SeriesStats;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.SeriesStatsTests
{
    [TestFixture]
    public class SeriesStatisticsFixture : DbTest<SeriesStatisticsRepository, Series>
    {
        private Series _series;
        private Episode _episode;
        private EpisodeFile _episodeFile;

        [SetUp]
        public void Setup()
        {
            _series = Builder<Series>.CreateNew()
                                        .With(s => s.Runtime = 30)
                                        .BuildNew();

            _series.Id = Db.Insert(_series).Id;

            _episode = Builder<Episode>.CreateNew()
                                          .With(e => e.EpisodeFileId = 0)
                                          .With(e => e.Monitored = false)
                                          .With(e => e.SeriesId = _series.Id)
                                          .With(e => e.AirDateUtc = DateTime.Today.AddDays(5))
                                          .BuildNew();

            _episodeFile = Builder<EpisodeFile>.CreateNew()
                                           .With(e => e.SeriesId = _series.Id)
                                           .With(e => e.Quality = new QualityModel(Quality.HDTV720p))
                                           .With(e => e.Languages = new List<Language> { Language.English })
                                           .BuildNew();
        }

        private void GivenEpisodeWithFile()
        {
            _episode.EpisodeFileId = 1;
        }

        private void GivenOldEpisode()
        {
            _episode.AirDateUtc = DateTime.Now.AddSeconds(-10);
        }

        private void GivenMonitoredEpisode()
        {
            _episode.Monitored = true;
        }

        private void GivenEpisode()
        {
            Db.Insert(_episode);
        }

        private void GivenEpisodeFile()
        {
            Db.Insert(_episodeFile);
        }

        [Test]
        public void should_get_stats_for_series()
        {
            GivenMonitoredEpisode();
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().NextAiring.Should().BeCloseTo(_episode.AirDateUtc.Value, TimeSpan.FromMilliseconds(1000));
            stats.First().PreviousAiring.Should().NotHaveValue();
        }

        [Test]
        public void should_not_have_next_airing_for_episode_with_file()
        {
            GivenEpisodeWithFile();
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().NextAiring.Should().NotHaveValue();
        }

        [Test]
        public void should_have_previous_airing_for_old_episode_without_file_monitored()
        {
            GivenMonitoredEpisode();
            GivenOldEpisode();
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().NextAiring.Should().NotHaveValue();
            stats.First().PreviousAiring.Should().BeCloseTo(_episode.AirDateUtc.Value, TimeSpan.FromMilliseconds(1000));
        }

        [Test]
        public void should_not_have_previous_airing_for_old_episode_without_file_unmonitored()
        {
            GivenOldEpisode();
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().NextAiring.Should().NotHaveValue();
            stats.First().PreviousAiring.Should().NotHaveValue();
        }

        [Test]
        public void should_not_include_unmonitored_episode_in_episode_count()
        {
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().EpisodeCount.Should().Be(0);
        }

        [Test]
        public void should_include_unmonitored_episode_with_file_in_episode_count()
        {
            GivenEpisodeWithFile();
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().EpisodeCount.Should().Be(1);
        }

        [Test]
        public void should_have_size_on_disk_of_zero_when_no_episode_file()
        {
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().SizeOnDisk.Should().Be(0);
        }

        [Test]
        public void should_have_size_on_disk_when_episode_file_exists()
        {
            GivenEpisodeWithFile();
            GivenEpisode();
            GivenEpisodeFile();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().SizeOnDisk.Should().Be(_episodeFile.Size);
        }

        [Test]
        public void should_not_duplicate_size_for_multi_episode_files()
        {
            GivenEpisodeWithFile();
            GivenEpisode();
            GivenEpisodeFile();

            var episode2 = _episode.JsonClone();

            episode2.Id = 0;
            episode2.EpisodeNumber += 1;

            Db.Insert(episode2);

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().SizeOnDisk.Should().Be(_episodeFile.Size);
        }

        [Test]
        public void should_have_empty_video_dynamic_range_types_when_no_episode_file()
        {
            GivenEpisode();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().BeEmpty();
        }

        [Test]
        public void should_have_empty_video_dynamic_range_types_when_media_info_is_missing()
        {
            GivenEpisodeWithFile();
            GivenEpisode();
            GivenEpisodeFile();

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().BeEmpty();
        }

        [Test]
        public void should_ignore_sdr_files_when_collecting_video_dynamic_range_types()
        {
            GivenEpisodeWithFile();
            GivenEpisode();
            GivenEpisodeFileWithHdrFormat(HdrFormat.None);

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().BeEmpty();
        }

        [Test]
        public void should_collect_video_dynamic_range_type_from_episode_file()
        {
            GivenEpisodeWithFile();
            GivenEpisode();
            GivenEpisodeFileWithHdrFormat(HdrFormat.DolbyVision);

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().Equal("DV");
        }

        [Test]
        public void should_collect_distinct_video_dynamic_range_types_from_multiple_files()
        {
            GivenEpisode();

            InsertEpisodeFile(1, 1, HdrFormat.DolbyVisionHdr10);
            InsertEpisodeFile(1, 2, HdrFormat.Hdr10);
            InsertEpisodeFile(1, 3, HdrFormat.DolbyVisionHdr10);
            InsertEpisodeFile(1, 4, HdrFormat.None);

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().Equal("DV HDR10", "HDR10");
        }

        [Test]
        public void should_collect_video_dynamic_range_types_across_seasons()
        {
            var seasonTwoEpisode = _episode.JsonClone();
            seasonTwoEpisode.Id = 0;
            seasonTwoEpisode.SeasonNumber = 2;
            seasonTwoEpisode.EpisodeNumber = 1;

            GivenEpisode();
            Db.Insert(seasonTwoEpisode);

            InsertEpisodeFile(1, 1, HdrFormat.DolbyVision);
            InsertEpisodeFile(2, 1, HdrFormat.Hdr10Plus);

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(2);
            stats.SelectMany(s => s.VideoDynamicRangeTypes).Distinct().Should().BeEquivalentTo("DV", "HDR10Plus");
        }

        private void GivenEpisodeFileWithHdrFormat(HdrFormat hdrFormat)
        {
            _episodeFile.MediaInfo = new MediaInfoModel
            {
                VideoHdrFormat = hdrFormat
            };

            GivenEpisodeFile();
        }

        private void InsertEpisodeFile(int seasonNumber, int idHint, HdrFormat hdrFormat)
        {
            var episodeFile = Builder<EpisodeFile>.CreateNew()
                .With(e => e.SeriesId = _series.Id)
                .With(e => e.SeasonNumber = seasonNumber)
                .With(e => e.Quality = new QualityModel(Quality.HDTV720p))
                .With(e => e.Languages = new List<Language> { Language.English })
                .With(e => e.MediaInfo = new MediaInfoModel { VideoHdrFormat = hdrFormat })
                .With(e => e.RelativePath = $"Season {seasonNumber}/file{idHint}.mkv")
                .BuildNew();

            Db.Insert(episodeFile);
        }
    }
}
