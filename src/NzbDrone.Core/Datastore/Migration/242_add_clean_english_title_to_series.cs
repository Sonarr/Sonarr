using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(242)]
    public class add_clean_english_title_to_series : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Series").AddColumn("CleanEnglishTitle").AsString().Nullable();

            Create.Index().OnTable("Series").OnColumn("CleanEnglishTitle");

            // Language 1 is English
            Execute.Sql("UPDATE \"Series\" SET \"CleanEnglishTitle\" = " +
                        "(SELECT MIN(NULLIF(\"SeriesTranslations\".\"CleanTitle\", '')) FROM \"SeriesTranslations\" " +
                        "WHERE \"SeriesTranslations\".\"SeriesId\" = \"Series\".\"Id\" AND \"SeriesTranslations\".\"Language\" = 1)");
        }
    }
}
