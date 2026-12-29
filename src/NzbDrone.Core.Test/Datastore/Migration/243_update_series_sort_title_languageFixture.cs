using System.Linq;
using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration
{
    [TestFixture]
    public class update_series_sort_title_languageFixture : MigrationTest<update_series_sort_title_language>
    {
        private string MigrateSortTitle(string title, string sortTitle, Language language)
        {
            var db = WithDapperMigrationTestDb(c =>
            {
                c.Insert.IntoTable("Series").Row(new
                {
                    TvdbId = 1,
                    TmdbId = 0,
                    TvRageId = 0,
                    TvMazeId = 0,
                    Title = title,
                    CleanTitle = title.ToLower(),
                    SortTitle = sortTitle,
                    TitleSlug = "title",
                    Status = 1,
                    Images = "[]",
                    Path = "/series/title",
                    Monitored = true,
                    SeasonFolder = true,
                    Runtime = 0,
                    SeriesType = 0,
                    UseSceneNumbering = false,
                    OriginalLanguage = 1,
                    MonitorNewItems = 0,
                    MalIds = "[]",
                    AniListIds = "[]",
                    Language = language.Id
                });
            });

            return db.Query<string>("SELECT \"SortTitle\" FROM \"Series\"").First();
        }

        [Test]
        public void should_remove_article_for_series_language()
        {
            MigrateSortTitle("L'Art du crime", "lart du crime", Language.French).Should().Be("art du crime");
        }

        [Test]
        public void should_not_change_sort_title_for_english_series()
        {
            MigrateSortTitle("Les Misérables", "les misérables", Language.English).Should().Be("les misérables");
        }
    }
}
