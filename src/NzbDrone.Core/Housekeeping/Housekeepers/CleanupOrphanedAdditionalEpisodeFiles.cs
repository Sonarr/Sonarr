using Dapper;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Housekeeping.Housekeepers
{
    public class CleanupOrphanedAdditionalEpisodeFiles : IHousekeepingTask
    {
        private readonly IMainDatabase _database;

        public CleanupOrphanedAdditionalEpisodeFiles(IMainDatabase database)
        {
            _database = database;
        }

        public void Clean()
        {
            using var mapper = _database.OpenConnection();

            // Links to an episode or file that no longer exists
            mapper.Execute(@"DELETE FROM ""AdditionalEpisodeFiles""
                                     WHERE ""Id"" IN (
                                     SELECT ""AdditionalEpisodeFiles"".""Id"" FROM ""AdditionalEpisodeFiles""
                                     LEFT OUTER JOIN ""Episodes""
                                     ON ""AdditionalEpisodeFiles"".""EpisodeId"" = ""Episodes"".""Id""
                                     LEFT OUTER JOIN ""EpisodeFiles""
                                     ON ""AdditionalEpisodeFiles"".""EpisodeFileId"" = ""EpisodeFiles"".""Id""
                                     WHERE ""Episodes"".""Id"" IS NULL OR ""EpisodeFiles"".""Id"" IS NULL)");

            // Links duplicating the primary file of the episode
            mapper.Execute(@"DELETE FROM ""AdditionalEpisodeFiles""
                                     WHERE ""Id"" IN (
                                     SELECT ""AdditionalEpisodeFiles"".""Id"" FROM ""AdditionalEpisodeFiles""
                                     INNER JOIN ""Episodes""
                                     ON ""AdditionalEpisodeFiles"".""EpisodeId"" = ""Episodes"".""Id""
                                     WHERE ""AdditionalEpisodeFiles"".""EpisodeFileId"" = ""Episodes"".""EpisodeFileId"")");
        }
    }
}
