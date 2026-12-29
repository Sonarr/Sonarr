using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.SeriesTranslationTests
{
    [TestFixture]
    public class SeriesTranslationRepositoryFixture : DbTest<SeriesTranslationRepository, SeriesTranslation>
    {
        private void GivenTranslation(int seriesId, Language language, string cleanTitle)
        {
            Subject.Insert(new SeriesTranslation { SeriesId = seriesId, Language = language, CleanTitle = cleanTitle });
        }

        [Test]
        public void should_find_by_title_in_requested_language()
        {
            GivenTranslation(1, Language.English, "taskmasterse");
            GivenTranslation(1, Language.German, "germantitle");
            GivenTranslation(2, Language.English, "taskmaster");

            Subject.FindByTitle("taskmasterse", Language.English).Should().ContainSingle().Which.SeriesId.Should().Be(1);
            Subject.FindByTitle("germantitle", Language.English).Should().BeEmpty();
        }

        [Test]
        public void should_find_all_translations_sharing_a_title()
        {
            GivenTranslation(1, Language.English, "show");
            GivenTranslation(2, Language.English, "show");

            Subject.FindByTitle("show", Language.English).Should().HaveCount(2);
        }

        [Test]
        public void should_find_inexact_match_in_requested_language()
        {
            GivenTranslation(1, Language.English, "taskmasterse");
            GivenTranslation(1, Language.German, "special");
            GivenTranslation(2, Language.English, "taskmaster");

            Subject.FindByTitleInexact("taskmastersespecial", Language.English).Select(t => t.SeriesId).Should().BeEquivalentTo(new List<int> { 1, 2 });
            Subject.FindByTitleInexact("taskmasterspecial", Language.English).Should().ContainSingle().Which.SeriesId.Should().Be(2);
        }

        [TestCase(null)]
        [TestCase("")]
        public void should_not_match_missing_title(string cleanTitle)
        {
            GivenTranslation(1, Language.English, cleanTitle);

            Subject.FindByTitle(cleanTitle, Language.English).Should().BeEmpty();
            Subject.FindByTitleInexact("taskmasterse", Language.English).Should().BeEmpty();
        }
    }
}
