using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.SeriesStats;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.SeriesStatsTests
{
    [TestFixture]
    public class SeriesStatisticsServiceFixture : CoreTest<SeriesStatisticsService>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.GetAllSeriesQualityProfiles())
                  .Returns(new Dictionary<int, int> { { 1, 1 } });

            Mocker.GetMock<IQualityProfileService>()
                  .Setup(s => s.All())
                  .Returns(new List<QualityProfile>());
        }

        [Test]
        public void should_aggregate_distinct_video_dynamic_range_types_across_seasons()
        {
            Mocker.GetMock<ISeriesStatisticsRepository>()
                  .Setup(s => s.SeriesStatistics())
                  .Returns(new List<SeasonStatistics>
                  {
                      new SeasonStatistics
                      {
                          SeriesId = 1,
                          SeasonNumber = 1,
                          VideoHdrFormatsString = "dolbyVision|hdr10|none"
                      },
                      new SeasonStatistics
                      {
                          SeriesId = 1,
                          SeasonNumber = 2,
                          VideoHdrFormatsString = "hdr10|dolbyVisionHdr10"
                      }
                  });

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().Equal("DV", "DV HDR10", "HDR10");
        }

        [Test]
        public void should_return_empty_video_dynamic_range_types_when_values_are_missing()
        {
            Mocker.GetMock<ISeriesStatisticsRepository>()
                  .Setup(s => s.SeriesStatistics())
                  .Returns(new List<SeasonStatistics>
                  {
                      new SeasonStatistics
                      {
                          SeriesId = 1,
                          SeasonNumber = 1,
                          VideoHdrFormatsString = null
                      },
                      new SeasonStatistics
                      {
                          SeriesId = 1,
                          SeasonNumber = 2,
                          VideoHdrFormatsString = "none|"
                      }
                  });

            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            stats.First().VideoDynamicRangeTypes.Should().BeEmpty();
        }
    }
}
