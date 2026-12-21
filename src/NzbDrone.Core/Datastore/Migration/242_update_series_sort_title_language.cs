using System.Collections.Generic;
using System.Data;
using System.Linq;
using Dapper;
using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(242)]
    public class update_series_sort_title_language : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Execute.WithConnection(UpdateSortTitles);
        }

        private void UpdateSortTitles(IDbConnection conn, IDbTransaction tran)
        {
            var updated = new List<object>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tran;
                cmd.CommandText = "SELECT \"Id\", \"TvdbId\", \"Title\", \"SortTitle\", \"Language\" FROM \"Series\" WHERE \"Language\" != 1";

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var id = reader.GetInt32(0);
                        var tvdbId = reader.GetInt32(1);
                        var title = reader.GetString(2);
                        var sortTitle = reader.IsDBNull(3) ? null : reader.GetString(3);
                        var languageId = reader.GetInt32(4);

                        var language = Language.All.FirstOrDefault(l => l.Id == languageId);
                        var newSortTitle = SeriesTitleNormalizer.Normalize(title, tvdbId, language);

                        if (newSortTitle != sortTitle)
                        {
                            updated.Add(new
                            {
                                SortTitle = newSortTitle,
                                Id = id
                            });
                        }
                    }
                }
            }

            var updateSql = "UPDATE \"Series\" SET \"SortTitle\" = @SortTitle WHERE \"Id\" = @Id";
            conn.Execute(updateSql, updated, transaction: tran);
        }
    }
}
