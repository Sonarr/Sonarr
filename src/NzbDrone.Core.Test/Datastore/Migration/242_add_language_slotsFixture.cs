using System.Linq;
using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore.Migration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Datastore.Migration;

[TestFixture]
public class add_language_slotsFixture : MigrationTest<add_language_slots>
{
    [Test]
    public void should_default_wanted_languages_to_empty_for_existing_series()
    {
        var db = WithDapperMigrationTestDb(c =>
        {
            c.Insert.IntoTable("Series").Row(new
            {
                TvdbId = 1,
                TmdbId = 0,
                Title = "Title",
                CleanTitle = "title",
                TitleSlug = "title",
                Status = 1,
                Images = "[]",
                Path = "/series/1",
                Monitored = true,
                SeasonFolder = true,
                Runtime = 0,
                SeriesType = 0,
                UseSceneNumbering = false,
                TvRageId = 0,
                TvMazeId = 0,
                OriginalLanguage = 1,
                MonitorNewItems = 0,
                MalIds = "[]",
                AniListIds = "[]"
            });
        });

        var wanted = db.Query<string>("SELECT \"WantedLanguages\" FROM \"Series\"");

        wanted.Should().ContainSingle().Which.Should().Be("[]");
    }

    [Test]
    public void should_create_additional_episode_files_table_with_unique_episode_file_pair()
    {
        var db = WithDapperMigrationTestDb();

        db.Execute("INSERT INTO \"AdditionalEpisodeFiles\" (\"SeriesId\", \"EpisodeId\", \"EpisodeFileId\") VALUES (1, 10, 2)");
        db.Execute("INSERT INTO \"AdditionalEpisodeFiles\" (\"SeriesId\", \"EpisodeId\", \"EpisodeFileId\") VALUES (1, 10, 3)");

        db.Query<int>("SELECT COUNT(*) FROM \"AdditionalEpisodeFiles\"").Single().Should().Be(2);

        Assert.That(() => db.Execute("INSERT INTO \"AdditionalEpisodeFiles\" (\"SeriesId\", \"EpisodeId\", \"EpisodeFileId\") VALUES (1, 10, 2)"),
                    Throws.Exception);
    }
}
