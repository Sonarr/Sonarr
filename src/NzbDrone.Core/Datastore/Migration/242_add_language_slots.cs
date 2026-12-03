using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(242)]
    public class add_language_slots : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("Series").AddColumn("WantedLanguages").AsString().WithDefaultValue("[]");

            Create.TableForModel("AdditionalEpisodeFiles")
                .WithColumn("SeriesId").AsInt32().Indexed()
                .WithColumn("EpisodeId").AsInt32()
                .WithColumn("EpisodeFileId").AsInt32().Indexed();

            Create.Index().OnTable("AdditionalEpisodeFiles")
                .OnColumn("EpisodeId").Ascending()
                .OnColumn("EpisodeFileId").Ascending()
                .WithOptions().Unique();
        }
    }
}
