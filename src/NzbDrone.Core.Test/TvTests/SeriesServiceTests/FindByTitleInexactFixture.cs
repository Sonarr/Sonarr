using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.SeriesServiceTests
{
    [TestFixture]
    public class FindByTitleInexactFixture : CoreTest<SeriesService>
    {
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

        [TestCase("Bast.i.Test.Special.Title", 325248)]
        [TestCase("Taskmaster.SE.Special.Title", 325248)]
        [TestCase("Taskmaster.Special.Title", 312995)]
        public void should_match_english_title(string title, int tvdbId)
        {
            GivenSeries(new Series { Id = 1, TvdbId = 312995, Title = "Taskmaster", CleanTitle = "taskmaster", CleanOriginalTitle = "taskmaster", CleanEnglishTitle = "taskmaster" },
                        new Series { Id = 2, TvdbId = 325248, Title = "Bäst i test", CleanTitle = "bastitest", CleanOriginalTitle = "bastitest", CleanEnglishTitle = "taskmasterse" });

            Subject.FindByTitleInexact(title).TvdbId.Should().Be(tvdbId);
        }

        [Test]
        public void should_prefer_title_then_original_title_then_english_title_for_the_same_match()
        {
            var english = new Series { Id = 1, Title = "First", CleanTitle = "first", CleanEnglishTitle = "show" };
            var original = new Series { Id = 2, Title = "Second", CleanTitle = "second", CleanOriginalTitle = "show" };
            var title = new Series { Id = 3, Title = "Show", CleanTitle = "show" };

            GivenSeries(english, original);
            Subject.FindByTitleInexact("Show.Special.Title").Should().Be(original);

            GivenSeries(english, original, title);
            Subject.FindByTitleInexact("Show.Special.Title").Should().Be(title);
        }

        [Test]
        public void should_return_null_when_multiple_series_share_an_english_title()
        {
            GivenSeries(new Series { Id = 1, Title = "First", CleanTitle = "first", CleanEnglishTitle = "show" },
                        new Series { Id = 2, Title = "Second", CleanTitle = "second", CleanEnglishTitle = "show" });

            Subject.FindByTitleInexact("Show.Special.Title").Should().BeNull();
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_ignore_missing_english_title(string cleanEnglishTitle)
        {
            var match = new Series { Id = 2, Title = "Show Extra", CleanTitle = "showextra", CleanEnglishTitle = cleanEnglishTitle };

            GivenSeries(new Series { Id = 1, Title = "Show", CleanTitle = "show", CleanEnglishTitle = cleanEnglishTitle }, match);

            Subject.FindByTitleInexact("Show.Extra.Special.Title").Should().Be(match);
        }
    }
}
