using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.SeriesServiceTests
{
    [TestFixture]
    public class FindByTitleInexactFixture : CoreTest<SeriesService>
    {
        [SetUp]
        public void Setup()
        {
            GivenEnglishTitles();
        }

        private void GivenEnglishTitles(params (int SeriesId, string CleanTitle)[] titles)
        {
            Mocker.GetMock<ISeriesTranslationService>()
                .Setup(s => s.FindByTitleInexact(It.IsAny<string>(), Language.English))
                .Returns(titles.Select(t => new SeriesTranslation { SeriesId = t.SeriesId, Language = Language.English, CleanTitle = t.CleanTitle }).ToList());
        }

        private void GivenSeriesWithEnglishTitle(params Series[] series)
        {
            Mocker.GetMock<ISeriesRepository>()
                .Setup(s => s.FindByIds(It.IsAny<List<int>>()))
                .Returns<List<int>>(ids => series.Where(s => ids.Contains(s.Id)).ToList());
        }

        private void GivenSeries(params Series[] series)
        {
            Mocker.GetMock<ISeriesRepository>()
                .Setup(s => s.FindByTitleInexact(It.IsAny<string>()))
                .Returns(new List<Series>(series));
        }

        [Test]
        public void should_return_series_when_multiple_match_only_by_original_title()
        {
            var first = new Series { Title = "Translated One", CleanTitle = "translatedone", CleanOriginalTitle = "kaguya" };
            var second = new Series { Title = "Translated Two", CleanTitle = "translatedtwo", CleanOriginalTitle = "railgun" };

            GivenSeries(first, second);

            Subject.FindByTitleInexact("Kaguya Railgun 1080p").Should().Be(first);
        }

        [Test]
        public void should_prefer_leftmost_match_across_title_and_original_title()
        {
            var first = new Series { Title = "Railgun", CleanTitle = "railgun" };
            var second = new Series { Title = "Translated", CleanTitle = "translated", CleanOriginalTitle = "kaguya" };

            GivenSeries(first, second);

            Subject.FindByTitleInexact("Kaguya Railgun 1080p").Should().Be(second);
        }

        [Test]
        public void should_return_longest_match_when_multiple_series_match()
        {
            var longest = new Series { Id = 2, Title = "Show Extra", CleanTitle = "showextra" };

            GivenSeries(new Series { Id = 1, Title = "Show", CleanTitle = "show" }, longest);

            Subject.FindByTitleInexact("Show.Extra.Special.Title").Should().Be(longest);
        }

        [Test]
        public void should_return_series_when_its_title_and_original_title_are_the_same()
        {
            var match = new Series { Id = 2, Title = "Show Extra", CleanTitle = "showextra", CleanOriginalTitle = "showextra" };

            GivenSeries(new Series { Id = 1, Title = "Show", CleanTitle = "show" }, match);

            Subject.FindByTitleInexact("Show.Extra.Special.Title").Should().Be(match);
        }

        [Test]
        public void should_return_null_when_multiple_series_match_equally()
        {
            GivenSeries(new Series { Id = 1, Title = "Show", CleanTitle = "show" },
                        new Series { Id = 2, Title = "Show", CleanTitle = "show" });

            Subject.FindByTitleInexact("Show.Special.Title").Should().BeNull();
        }

        [Test]
        public void should_match_only_by_english_title()
        {
            var match = new Series { Id = 2, TvdbId = 325248, Title = "Bäst i test", CleanTitle = "bastitest", CleanOriginalTitle = "bastitest" };

            GivenEnglishTitles((2, "taskmasterse"));
            GivenSeriesWithEnglishTitle(match);
            GivenSeries();

            Subject.FindByTitleInexact("Taskmaster.SE.Special.Title").Should().Be(match);
        }

        [Test]
        public void should_prefer_longer_english_title_over_title()
        {
            var match = new Series { Id = 2, TvdbId = 325248, Title = "Bäst i test", CleanTitle = "bastitest", CleanOriginalTitle = "bastitest" };

            GivenEnglishTitles((1, "taskmaster"), (2, "taskmasterse"));
            GivenSeriesWithEnglishTitle(new Series { Id = 1, Title = "Taskmaster", CleanTitle = "taskmaster" }, match);
            GivenSeries(new Series { Id = 1, Title = "Taskmaster", CleanTitle = "taskmaster" });

            Subject.FindByTitleInexact("Taskmaster.SE.Special.Title").Should().Be(match);
        }

        [Test]
        public void should_return_series_when_it_matches_by_title_and_english_title()
        {
            var match = new Series { Id = 1, Title = "Taskmaster", CleanTitle = "taskmaster" };

            GivenEnglishTitles((1, "taskmaster"));
            GivenSeriesWithEnglishTitle(new Series { Id = 1, Title = "Taskmaster", CleanTitle = "taskmaster" });
            GivenSeries(match);

            Subject.FindByTitleInexact("Taskmaster.Special.Title").Should().Be(match);
        }

        [Test]
        public void should_prefer_title_then_original_title_then_english_title_for_the_same_match()
        {
            var english = new Series { Id = 1, Title = "First", CleanTitle = "first" };
            var original = new Series { Id = 2, Title = "Second", CleanTitle = "second", CleanOriginalTitle = "show" };
            var title = new Series { Id = 3, Title = "Show", CleanTitle = "show" };

            GivenEnglishTitles((1, "show"));
            GivenSeriesWithEnglishTitle(english);
            GivenSeries(original);
            Subject.FindByTitleInexact("Show.Special.Title").Should().Be(original);

            GivenSeries(original, title);
            Subject.FindByTitleInexact("Show.Special.Title").Should().Be(title);
        }

        [Test]
        public void should_return_null_when_multiple_series_share_an_english_title()
        {
            GivenEnglishTitles((1, "show"), (2, "show"));
            GivenSeriesWithEnglishTitle(new Series { Id = 1, Title = "First", CleanTitle = "first" },
                                        new Series { Id = 2, Title = "Second", CleanTitle = "second" });
            GivenSeries();

            Subject.FindByTitleInexact("Show.Special.Title").Should().BeNull();
        }
    }
}
