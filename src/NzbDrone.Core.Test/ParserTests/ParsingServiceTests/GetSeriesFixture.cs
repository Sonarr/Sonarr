using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.DataAugmentation.Scene;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.ParserTests.ParsingServiceTests
{
    [TestFixture]
    public class GetSeriesFixture : CoreTest<ParsingService>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new List<Series>());
        }

        [Test]
        public void should_use_passed_in_title_when_it_cannot_be_parsed()
        {
            const string title = "30 Stone";

            Subject.GetSeries(title);

            Mocker.GetMock<ISeriesService>()
                  .Verify(s => s.FindAllByTitle(title), Times.Once());
        }

        [Test]
        public void should_use_parsed_series_title()
        {
            const string title = "30.Stone.S01E01.720p.hdtv";

            Subject.GetSeries(title);

            Mocker.GetMock<ISeriesService>()
                  .Verify(s => s.FindAllByTitle(Parser.Parser.ParseTitle(title).SeriesTitle), Times.Once());
        }

        [Test]
        public void should_fallback_to_title_without_year_and_year_when_title_lookup_fails()
        {
            const string title = "Show.2004.S01E01.720p.hdtv";
            var parsedEpisodeInfo = Parser.Parser.ParseTitle(title);

            Subject.GetSeries(title);

            Mocker.GetMock<ISeriesService>()
                  .Verify(s => s.FindAllByTitle(parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear,
                                             parsedEpisodeInfo.SeriesTitleInfo.Year),
                      Times.Once());
        }

        [Test]
        public void should_report_ambiguous_series_when_title_matches_multiple_series()
        {
            var series = new Series { Id = 1, Title = "30 Stone", TvdbId = 100 };
            var otherSeries = new Series { Id = 2, Title = "30 Stone", TvdbId = 200 };

            Mocker.GetMock<ISeriesService>().Setup(v => v.FindAllByTitle("30 Stone")).Returns(new List<Series> { series, otherSeries });

            var result = Subject.GetSeriesMatch("30.Stone.S01E01.720p.hdtv");

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { series, otherSeries });
        }

        [Test]
        public void should_parse_concatenated_title()
        {
            var series = new Series { TvdbId = 100 };
            Mocker.GetMock<ISeriesService>().Setup(v => v.FindAllByTitle("Welcome")).Returns(new List<Series> { series });
            Mocker.GetMock<ISceneMappingService>().Setup(v => v.FindTvdbId("Mairimashita", It.IsAny<string>(), It.IsAny<int>())).Returns(100);

            var result = Subject.GetSeries("Welcome (Mairimashita).S01E01.720p.WEB-DL-Viva");

            result.Should().NotBeNull();
            result.TvdbId.Should().Be(100);
        }

        [Test]
        public void should_report_alias_match_type_when_matched_by_scene_mapping()
        {
            var series = new Series { Id = 1, TvdbId = 100 };

            Mocker.GetMock<ISceneMappingService>().Setup(v => v.FindTvdbId("30 Stone", It.IsAny<string>(), It.IsAny<int>())).Returns(100);
            Mocker.GetMock<ISeriesService>().Setup(v => v.FindByTvdbId(100)).Returns(series);

            var result = Subject.GetSeriesMatch("30.Stone.S01E01.720p.hdtv");

            result.Series.Should().Be(series);
            result.MatchType.Should().Be(SeriesMatchType.Alias);
        }

        [Test]
        public void should_report_title_match_type_when_matched_by_title()
        {
            var series = new Series { Id = 1, TvdbId = 100 };

            Mocker.GetMock<ISeriesService>().Setup(v => v.FindAllByTitle("30 Stone")).Returns(new List<Series> { series });

            var result = Subject.GetSeriesMatch("30.Stone.S01E01.720p.hdtv");

            result.Series.Should().Be(series);
            result.MatchType.Should().Be(SeriesMatchType.Title);
        }

        private readonly Series _swedish = new Series { Id = 1, TvdbId = 325248, Title = "Bäst i test", CleanTitle = "bastitest", CleanOriginalTitle = "bastitest", Translations = [new SeriesTranslation { Language = Language.English, CleanTitle = "taskmasterse" }] };
        private readonly Series _british = new Series { Id = 2, TvdbId = 312995, Title = "Taskmaster", CleanTitle = "taskmaster", CleanOriginalTitle = "taskmaster", Translations = [new SeriesTranslation { Language = Language.English, CleanTitle = "taskmaster" }] };

        // Mirrors the lookups in SeriesRepository
        private void GivenLibrary(params Series[] library)
        {
            List<Series> FindByTitle(string title)
            {
                var cleanTitle = title.CleanSeriesTitle();
                var titleMatches = library.Where(s => s.CleanTitle == cleanTitle).ToList();

                return titleMatches.Any() ? titleMatches : library.Where(s => s.CleanOriginalTitle == cleanTitle).ToList();
            }

            List<Series> FindByEnglishTitle(string title)
            {
                return library.Where(s => s.Translations.Any(t => t.CleanTitle == title.CleanSeriesTitle())).ToList();
            }

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns<string>(FindByTitle);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns<string, int>((title, year) => FindByTitle(title).Where(s => s.Year == year).ToList());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>()))
                  .Returns<string>(FindByEnglishTitle);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns<string, int>((title, year) => FindByEnglishTitle(title).Where(s => s.Year == year).ToList());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvdbId(It.IsAny<int>()))
                  .Returns<int>(tvdbId => library.SingleOrDefault(s => s.TvdbId == tvdbId));
        }

        [TestCase("Bast.i.Test.S12E10.1080p.WEB.h264-GROUP", 325248)]
        [TestCase("Taskmaster.SE.S12E10.1080p.WEB.h264-GROUP", 325248)]
        [TestCase("Taskmaster (SE) - S12E10", 325248)]
        [TestCase("Taskmaster.S12E10.1080p.WEB.h264-GROUP", 312995)]
        public void should_match_english_title(string title, int tvdbId)
        {
            GivenLibrary(_british, _swedish);

            var result = Subject.GetSeriesMatch(title);

            result.Series.TvdbId.Should().Be(tvdbId);
            result.MatchType.Should().Be(SeriesMatchType.Title);
        }

        [Test]
        public void should_not_match_english_title_when_there_is_no_translation()
        {
            GivenLibrary(new Series { Id = 1, TvdbId = 325248, CleanTitle = "bastitest", CleanOriginalTitle = "bastitest" });

            Subject.GetSeries("Taskmaster.SE.S12E10.1080p.WEB.h264-GROUP").Should().BeNull();
            Subject.GetSeries("Bast.i.Test.S12E10.1080p.WEB.h264-GROUP").Should().NotBeNull();
        }

        [TestCase("Taskmaster.SE.S12E10.1080p.WEB.h264-GROUP")]
        [TestCase("Taskmaster (SE) - S12E10")]
        public void should_report_ambiguous_series_when_english_title_matches_multiple_series(string title)
        {
            var other = new Series { Id = 3, TvdbId = 100, CleanTitle = "other", Translations = [new SeriesTranslation { Language = Language.English, CleanTitle = "taskmasterse" }] };

            GivenLibrary(_british, _swedish, other);

            var result = Subject.GetSeriesMatch(title);

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { _swedish, other });
        }

        [Test]
        public void should_prefer_title_and_year_over_english_title_including_the_year()
        {
            var byTitle = new Series { Id = 1, TvdbId = 100, CleanTitle = "show", Year = 2004 };
            var byEnglishTitle = new Series { Id = 2, TvdbId = 200, CleanTitle = "other", Translations = [new SeriesTranslation { Language = Language.English, CleanTitle = "show2004" }], Year = 2004 };

            GivenLibrary(byTitle, byEnglishTitle);

            Subject.GetSeries("Show.2004.S01E01.720p.hdtv").Should().Be(byTitle);
        }

        [Test]
        public void should_prefer_scene_mapping_over_english_title_for_concatenated_title()
        {
            var mapped = new Series { Id = 1, TvdbId = 100, CleanTitle = "first" };
            var byEnglishTitle = new Series { Id = 2, TvdbId = 200, CleanTitle = "second", Translations = [new SeriesTranslation { Language = Language.English, CleanTitle = "mairimashita" }] };

            GivenLibrary(mapped, byEnglishTitle);
            Mocker.GetMock<ISceneMappingService>().Setup(v => v.FindTvdbId("Mairimashita", It.IsAny<string>(), It.IsAny<int>())).Returns(100);

            Subject.GetSeries("Welcome (Mairimashita).S01E01.720p.WEB-DL-Viva").Should().Be(mapped);
        }

        [Test]
        public void should_match_english_title_in_concatenated_title()
        {
            GivenLibrary(_british, _swedish);

            Subject.GetSeries("Unknown (Taskmaster SE).S01E01.720p.WEB-DL-Viva").Should().Be(_swedish);
        }
    }
}
