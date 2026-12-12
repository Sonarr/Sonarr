using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Core.Download;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.MediaFiles.EpisodeImport.Specifications
{
    // When language slots are turned off the extra language files stay in the series folder.
    // A disk scan should not import one of them over the episode's file, so a file in the series folder that carries
    // a language slot tag (e.g. "[DA]") is skipped when it misses a language the episode's file has: the one language
    // still wanted, or with no wanted languages any language of the existing file.
    public class ExtraLanguageCopySpecification : IImportDecisionEngineSpecification
    {
        private static readonly Regex LanguageSlotTagRegex = new Regex(@"\[[A-Z]{2,3}(?:\+[A-Z]{2,3})*\]", RegexOptions.Compiled);

        private readonly Logger _logger;

        public ExtraLanguageCopySpecification(Logger logger)
        {
            _logger = logger;
        }

        public ImportSpecDecision IsSatisfiedBy(LocalEpisode localEpisode, DownloadClientItem downloadClientItem)
        {
            if (!localEpisode.ExistingFile || localEpisode.Series.IsMultiLanguage())
            {
                return ImportSpecDecision.Accept();
            }

            if (!LanguageSlotTagRegex.IsMatch(Path.GetFileNameWithoutExtension(localEpisode.Path) ?? string.Empty))
            {
                return ImportSpecDecision.Accept();
            }

            var languages = KnownLanguages(new EpisodeFile { Languages = localEpisode.Languages, MediaInfo = localEpisode.MediaInfo });

            if (!languages.Any())
            {
                return ImportSpecDecision.Accept();
            }

            var wanted = LanguageSlotHelper.GetWantedLanguages(localEpisode.Series);

            foreach (var episode in localEpisode.Episodes.Where(e => e.EpisodeFileId > 0))
            {
                var episodeFile = episode.EpisodeFile?.Value;

                if (episodeFile == null)
                {
                    continue;
                }

                var existingLanguages = KnownLanguages(episodeFile);
                var required = wanted.Count == 1 ? wanted.Intersect(existingLanguages).ToList() : existingLanguages;

                if (required.Any() && !LanguageSlotHelper.CoversAll(languages, required))
                {
                    _logger.Debug("{0} looks like an extra language copy ({1}) of an episode that already has a file ({2}), skipping", localEpisode.Path, string.Join(", ", languages), string.Join(", ", existingLanguages));

                    return ImportSpecDecision.Reject(ImportRejectionReason.ExtraLanguageCopy,
                        "Extra language copy ({0}) of an episode that already has a file ({1}), keeping one file per language is off for this series",
                        string.Join(", ", languages),
                        string.Join(", ", existingLanguages));
                }
            }

            return ImportSpecDecision.Accept();
        }

        private static List<Language> KnownLanguages(EpisodeFile file)
        {
            return LanguageSlotHelper.GetFileLanguages(file)
                                     .Where(l => l != Language.Unknown && l != Language.Original)
                                     .ToList();
        }
    }
}
