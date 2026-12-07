using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.MediaFiles.EpisodeImport;

namespace NzbDrone.Core.Download
{
    public static class DownloadImportCompletion
    {
        public static bool AllEpisodesImported(IEnumerable<ImportResult> importResults, int expectedEpisodeCount)
        {
            return importResults.Where(c => c.Result == ImportResultType.Imported)
                                .SelectMany(c => c.ImportDecision.LocalEpisode.Episodes)
                                .Count() >= Math.Max(1, expectedEpisodeCount);
        }
    }
}
