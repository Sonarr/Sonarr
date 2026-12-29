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
    public class FindAllByEnglishTitleFixture : CoreTest<SeriesService>
    {
        private void GivenMatches(params Series[] series)
        {
            Mocker.GetMock<ISeriesTranslationService>()
                .Setup(s => s.FindByTitle("show", Language.English))
                .Returns(series.Select(s => new SeriesTranslation { SeriesId = s.Id, Language = Language.English, CleanTitle = "show" }).ToList());

            Mocker.GetMock<ISeriesRepository>()
                .Setup(s => s.FindByIds(It.IsAny<List<int>>()))
                .Returns<List<int>>(ids => series.Where(s => ids.Contains(s.Id)).ToList());
        }

        [Test]
        public void should_return_all_series_sharing_the_english_title()
        {
            GivenMatches(new Series { Id = 1, Year = 2015 }, new Series { Id = 2, Year = 2017 });

            Subject.FindAllByEnglishTitle("Show").Should().HaveCount(2);
        }

        [Test]
        public void should_filter_by_year()
        {
            GivenMatches(new Series { Id = 1, Year = 2015 }, new Series { Id = 2, Year = 2017 });

            Subject.FindAllByEnglishTitle("Show", 2017).Should().ContainSingle().Which.Id.Should().Be(2);
            Subject.FindAllByEnglishTitle("Show", 2020).Should().BeEmpty();
        }

        [Test]
        public void should_return_empty_list_when_nothing_matches()
        {
            GivenMatches();

            Subject.FindAllByEnglishTitle("Show").Should().BeEmpty();
        }
    }
}
