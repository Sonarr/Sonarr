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
    public class AddTranslationsFixture : DbTest<SeriesTranslationService, SeriesTranslation>
    {
        [SetUp]
        public void Setup()
        {
            Mocker.SetConstant<ISeriesTranslationRepository>(Mocker.Resolve<SeriesTranslationRepository>());
        }

        [Test]
        public void should_store_translations_for_each_series()
        {
            Subject.AddTranslations(new List<Series>
            {
                new Series
                {
                    Id = 1,
                    Translations = new List<SeriesTranslation>
                    {
                        new SeriesTranslation { Language = Language.English, CleanTitle = "first" },
                        new SeriesTranslation { Language = Language.German, CleanTitle = "erste" }
                    }
                },
                new Series { Id = 2 },
                new Series { Id = 3, Translations = new List<SeriesTranslation> { new SeriesTranslation { Language = Language.English, CleanTitle = "third" } } }
            });

            Subject.GetTranslations(1).Select(t => t.CleanTitle).Should().BeEquivalentTo("first", "erste");
            Subject.GetTranslations(2).Should().BeEmpty();
            Subject.GetTranslations(3).Select(t => t.CleanTitle).Should().BeEquivalentTo("third");
        }
    }
}
