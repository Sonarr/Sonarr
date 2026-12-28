using System.Linq;
using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration;

[TestFixture]
public class add_clean_english_title_to_seriesFixture : MigrationTest<add_clean_english_title_to_series>
{
    [Test]
    public void should_copy_clean_title_from_english_translation()
    {
        var db = WithDapperMigrationTestDb(c =>
        {
            InsertSeries(c, 1);
            InsertSeries(c, 2);
            InsertSeries(c, 3);
            InsertTranslation(c, 1, 14, "bastitest");
            InsertTranslation(c, 1, 1, "taskmasterse");
            InsertTranslation(c, 2, 14, "enbartsvensk");
            InsertTranslation(c, 3, 1, "");
        });

        db.Query<string>("SELECT \"CleanEnglishTitle\" FROM \"Series\" ORDER BY \"TvdbId\"")
          .ToList()
          .Should()
          .Equal("taskmasterse", null, null);
    }

    private static void InsertSeries(add_clean_english_title_to_series c, int id)
    {
        c.Insert.IntoTable("Series").Row(new
        {
            TvdbId = id,
            TmdbId = 0,
            TvRageId = 0,
            TvMazeId = 0,
            Title = "Title",
            CleanTitle = "title",
            TitleSlug = $"title-{id}",
            Status = 1,
            Images = "[]",
            Path = $"/series/{id}",
            Monitored = true,
            SeasonFolder = true,
            Runtime = 0,
            SeriesType = 0,
            UseSceneNumbering = false,
            OriginalLanguage = 1,
            MonitorNewItems = 0,
            MalIds = "[]",
            AniListIds = "[]"
        });
    }

    private static void InsertTranslation(add_clean_english_title_to_series c, int seriesId, int language, string cleanTitle)
    {
        c.Insert.IntoTable("SeriesTranslations").Row(new
        {
            SeriesId = seriesId,
            Language = language,
            Title = cleanTitle,
            CleanTitle = cleanTitle
        });
    }
}
