using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.SeriesRepositoryTests
{
    [TestFixture]

    public class SeriesRepositoryFixture : DbTest<SeriesRepository, Series>
    {
        [Test]
        public void should_lazyload_quality_profile()
        {
            var profile = new QualityProfile
                {
                    Items = Qualities.QualityFixture.GetDefaultQualities(Quality.Bluray1080p, Quality.DVD, Quality.HDTV720p),

                    Cutoff = Quality.Bluray1080p.Id,
                    Name = "TestProfile"
                };

            Mocker.Resolve<QualityProfileRepository>().Insert(profile);

            var series = Builder<Series>.CreateNew().BuildNew();
            series.QualityProfileId = profile.Id;

            Subject.Insert(series);

            StoredModel.QualityProfile.Should().NotBeNull();
        }

        private void GivenSeries()
        {
            var series = Builder<Series>.CreateListOfSize(2)
                .All()
                .With(a => a.Id = 0)
                .TheFirst(1)
                .With(x => x.CleanTitle = "crown")
                .TheNext(1)
                .With(x => x.CleanTitle = "crownextralong")
                .BuildList();

            Subject.InsertMany(series);
        }

        [TestCase("crow")]
        [TestCase("rownc")]
        public void should_find_no_inexact_matches(string cleanTitle)
        {
            GivenSeries();

            var found = Subject.FindByTitleInexact(cleanTitle);
            found.Should().BeEmpty();
        }

        [TestCase("crowna")]
        [TestCase("acrown")]
        [TestCase("acrowna")]
        public void should_find_one_inexact_match(string cleanTitle)
        {
            GivenSeries();

            var found = Subject.FindByTitleInexact(cleanTitle);
            found.Should().HaveCount(1);
            found.First().CleanTitle.Should().Be("crown");
        }

        [TestCase("crownextralong")]
        [TestCase("crownextralonga")]
        [TestCase("acrownextralong")]
        [TestCase("acrownextralonga")]
        public void should_find_two_inexact_matches(string cleanTitle)
        {
            GivenSeries();

            var found = Subject.FindByTitleInexact(cleanTitle);
            found.Should().HaveCount(2);
            found.Select(x => x.CleanTitle).Should().BeEquivalentTo(new[] { "crown", "crownextralong" });
        }

        [Test]
        public void should_find_all_series_with_an_ambiguous_title()
        {
            var series = Builder<Series>.CreateListOfSize(2)
                .All()
                .With(a => a.Id = 0)
                .With(a => a.CleanTitle = "breakingbad")
                .With(a => a.Year = 2008)
                .BuildList();

            Subject.InsertMany(series);

            Subject.FindAllByTitle("breakingbad").Should().HaveCount(2);
            Subject.FindAllByTitle("breakingbad", 2008).Should().HaveCount(2);
        }

        private void GivenSeries(int tvdbId, string cleanTitle, string cleanOriginalTitle, string cleanEnglishTitle, int year = 2015)
        {
            var series = Builder<Series>.CreateNew()
                .With(s => s.Id = 0)
                .With(s => s.TvdbId = tvdbId)
                .With(s => s.CleanTitle = cleanTitle)
                .With(s => s.CleanOriginalTitle = cleanOriginalTitle)
                .With(s => s.Year = year)
                .BuildNew();

            Subject.Insert(series);

            Mocker.Resolve<SeriesTranslationRepository>().InsertMany(new List<SeriesTranslation>
            {
                new SeriesTranslation { SeriesId = series.Id, Language = Language.English, CleanTitle = cleanEnglishTitle },
                new SeriesTranslation { SeriesId = series.Id, Language = Language.German, CleanTitle = "german" + cleanTitle }
            });
        }

        [Test]
        public void should_find_series_by_title_and_english_title()
        {
            GivenSeries(325248, "bastitest", "bastitest", "taskmasterse", 2017);
            GivenSeries(312995, "taskmaster", "taskmaster", "taskmaster", 2015);

            Subject.FindAllByTitle("bastitest").Should().ContainSingle().Which.TvdbId.Should().Be(325248);
            Subject.FindAllByEnglishTitle("taskmasterse").Should().ContainSingle().Which.TvdbId.Should().Be(325248);
            Subject.FindAllByEnglishTitle("taskmasterse", 2017).Should().ContainSingle().Which.TvdbId.Should().Be(325248);
            Subject.FindAllByEnglishTitle("taskmasterse", 2015).Should().BeEmpty();
            Subject.FindAllByEnglishTitle("taskmaster").Should().ContainSingle().Which.TvdbId.Should().Be(312995);
        }

        [Test]
        public void should_find_inexact_match_by_english_title()
        {
            GivenSeries(325248, "bastitest", "bastitest", "taskmasterse");

            Subject.FindByTitleInexact("bastitestspecial").Should().ContainSingle();
            Subject.FindByTitleInexact("taskmastersespecial").Should().ContainSingle();
            Subject.FindByTitleInexact("taskmasterspecial").Should().BeEmpty();
        }

        [Test]
        public void should_only_match_english_translation()
        {
            GivenSeries(325248, "bastitest", "original", "taskmasterse");

            Subject.FindAllByEnglishTitle("germanbastitest").Should().BeEmpty();
            Subject.FindAllByTitle("germanbastitest").Should().BeEmpty();
        }

        [Test]
        public void should_find_all_series_sharing_an_english_title()
        {
            GivenSeries(1, "first", "first", "show");
            GivenSeries(2, "second", "second", "show");

            Subject.FindAllByEnglishTitle("show").Should().HaveCount(2);
            Subject.FindAllByEnglishTitle("show", 2015).Should().HaveCount(2);
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_not_match_on_missing_english_title(string cleanEnglishTitle)
        {
            GivenSeries(1, "bastitest", "bastitest", cleanEnglishTitle);

            Subject.FindAllByEnglishTitle(cleanEnglishTitle).Should().BeEmpty();
            Subject.FindAllByEnglishTitle(cleanEnglishTitle, 2015).Should().BeEmpty();
            Subject.FindByTitleInexact("taskmasterse").Should().BeEmpty();
            Subject.FindByTitleInexact("bastitestspecial").Should().ContainSingle();
        }
    }
}
