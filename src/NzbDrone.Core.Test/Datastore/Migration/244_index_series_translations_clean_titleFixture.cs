using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common.Datastore;

namespace NzbDrone.Core.Test.Datastore.Migration;

[TestFixture]
public class index_series_translations_clean_titleFixture : MigrationTest<index_series_translations_clean_title>
{
    [Test]
    public void should_index_clean_title_and_keep_translations()
    {
        var db = WithDapperMigrationTestDb(c =>
        {
            c.Insert.IntoTable("SeriesTranslations").Row(new { SeriesId = 1, Title = "Show", CleanTitle = "show", Language = 1 });
            c.Insert.IntoTable("SeriesTranslations").Row(new { SeriesId = 2, Title = "Show", CleanTitle = "show", Language = 1 });
        });

        db.QuerySingle<int>("SELECT COUNT(*) FROM \"SeriesTranslations\" WHERE \"CleanTitle\" = 'show'").Should().Be(2);

        var indexes = PostgresDatabase.GetTestOptions()?.Host != null
            ? db.Query<string>("SELECT indexname FROM pg_indexes WHERE tablename = 'SeriesTranslations'")
            : db.Query<string>("SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'SeriesTranslations'");

        indexes.Should().Contain("IX_SeriesTranslations_CleanTitle");
    }
}
