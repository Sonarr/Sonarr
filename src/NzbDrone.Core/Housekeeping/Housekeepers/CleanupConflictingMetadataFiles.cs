using Dapper;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Housekeeping.Housekeepers
{
    public class CleanupConflictingMetadataFiles : IHousekeepingTask
    {
        private readonly IMainDatabase _database;

        public CleanupConflictingMetadataFiles(IMainDatabase database)
        {
            _database = database;
        }

        public void Clean()
        {
            using var mapper = _database.OpenConnection();
            mapper.Execute(@"DELETE FROM ""MetadataFiles""
                                     WHERE ""Type"" = 2
                                     AND (""SeriesId"", ""RelativePath"") IN (
                                         SELECT ""SeriesId"", ""RelativePath"" FROM ""MetadataFiles""
                                         WHERE ""Type"" = 2
                                         GROUP BY ""SeriesId"", ""RelativePath""
                                         HAVING COUNT(DISTINCT ""Consumer"") > 1
                                     )");
        }
    }
}
