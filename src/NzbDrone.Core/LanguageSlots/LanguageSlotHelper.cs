using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.LanguageSlots
{
    // Pure helpers for the "one file per wanted language" feature.
    // A "slot" is one of the series' wanted languages. A file fills every slot whose language it contains,
    // so a file with English and Danish audio fills both the English and the Danish slot.
    public static class LanguageSlotHelper
    {
        public static List<Language> GetWantedLanguages(Series series)
        {
            if (series?.WantedLanguages == null)
            {
                return new List<Language>();
            }

            return series.WantedLanguages
                .Where(l => l != null)
                .Select(l => l == Language.Original ? series.OriginalLanguage : l)
                .Where(l => l != null && l.Id > 0)
                .Distinct()
                .ToList();
        }

        // The feature is opt-in: zero or one wanted language keeps today's single file behaviour.
        public static bool IsMultiLanguage(this Series series)
        {
            return GetWantedLanguages(series).Count > 1;
        }

        public static List<Language> GetSlots(Series series, IEnumerable<Language> languages)
        {
            var set = (languages ?? Enumerable.Empty<Language>())
                .Where(l => l != null)
                .Select(l => l == Language.Original ? series.OriginalLanguage : l)
                .ToHashSet();

            return GetWantedLanguages(series).Where(set.Contains).ToList();
        }

        // Languages of a file: what was parsed/aggregated at import (which already prefers media info)
        // plus any audio languages from media info, so an older file without stored audio languages still counts.
        public static List<Language> GetFileLanguages(EpisodeFile episodeFile)
        {
            var languages = new List<Language>();

            if (episodeFile?.Languages != null)
            {
                languages.AddRange(episodeFile.Languages.Where(l => l != null));
            }

            var audioStreams = episodeFile?.MediaInfo?.AudioStreams;

            if (audioStreams != null)
            {
                foreach (var stream in audioStreams)
                {
                    if (stream?.Title != null && stream.Title.Contains("commentary", System.StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var language = stream?.Language == null ? null : IsoLanguages.Find(stream.Language)?.Language;

                    if (language != null)
                    {
                        languages.Add(language);
                    }
                }
            }

            return languages.Distinct().ToList();
        }

        public static List<Language> GetSlots(Series series, EpisodeFile episodeFile)
        {
            return GetSlots(series, GetFileLanguages(episodeFile));
        }

        public static List<Language> GetSlots(LocalEpisode localEpisode)
        {
            return GetSlots(localEpisode.Series, new EpisodeFile { Languages = localEpisode.Languages, MediaInfo = localEpisode.MediaInfo });
        }

        // Episodes that use a file, as their primary file or as an additional language slot file.
        // additionalEpisodeIds maps an episode file id to the ids of the episodes it is an additional file for.
        public static List<Episode> GetEpisodesForFile(IEnumerable<Episode> episodes, int episodeFileId, ILookup<int, int> additionalEpisodeIds)
        {
            var linkedEpisodeIds = additionalEpisodeIds?[episodeFileId].ToHashSet();

            return episodes.Where(e => e.EpisodeFileId == episodeFileId || (linkedEpisodeIds?.Contains(e.Id) ?? false)).ToList();
        }

        public static bool CoversAll(IEnumerable<Language> covering, IEnumerable<Language> required)
        {
            var set = covering.ToHashSet();

            return required.All(set.Contains);
        }

        public static string GetSlotToken(IEnumerable<Language> slots)
        {
            var codes = slots.Select(l => IsoLanguages.Get(l)?.TwoLetterCode?.ToUpperInvariant() ?? l.Name)
                             .Where(c => !string.IsNullOrWhiteSpace(c))
                             .Distinct()
                             .ToList();

            return codes.Any() ? $"[{string.Join("+", codes)}]" : string.Empty;
        }
    }
}
