using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.SeriesStats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.SeriesStatsTests
{
    [TestFixture]
    public class SeasonStatisticsFixture : CoreTest
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("none")]
        [TestCase("none|none")]
        public void should_return_empty_video_dynamic_range_types_for_missing_or_sdr_values(string videoHdrFormatsString)
        {
            var stats = new SeasonStatistics
            {
                VideoHdrFormatsString = videoHdrFormatsString
            };

            stats.VideoDynamicRangeTypes.Should().BeEmpty();
        }

        [Test]
        public void should_map_stored_hdr_formats_to_video_dynamic_range_types()
        {
            var stats = new SeasonStatistics
            {
                VideoHdrFormatsString = "dolbyVisionHdr10|hdr10|hlg10|unknownHdr"
            };

            stats.VideoDynamicRangeTypes.Should().Equal("DV HDR10", "HDR", "HDR10", "HLG");
        }

        [Test]
        public void should_ignore_unknown_hdr_format_values()
        {
            var stats = new SeasonStatistics
            {
                VideoHdrFormatsString = "notAFormat|dolbyVision"
            };

            stats.VideoDynamicRangeTypes.Should().Equal("DV");
        }
    }
}
