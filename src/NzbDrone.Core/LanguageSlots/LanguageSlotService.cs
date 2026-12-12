using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.LanguageSlots
{
    public interface ILanguageSlotService
    {
        Dictionary<int, List<EpisodeFile>> GetEpisodeFiles(Series series, List<Episode> episodes);
        List<Language> GetSlots(LocalEpisode localEpisode);
        void ApplySlotView(RemoteEpisode remoteEpisode);
        void ApplySlotView(LocalEpisode localEpisode);
        List<EpisodeFile> GetFilesToReplace(LocalEpisode localEpisode);
        Dictionary<int, List<int>> GetAdditionalEpisodeFileIds(int seriesId);
    }

    public class LanguageSlotService : ILanguageSlotService, IHandleAsync<SeriesDeletedEvent>, IHandle<SeriesEditedEvent>
    {
        private readonly IAdditionalEpisodeFileRepository _additionalEpisodeFileRepository;
        private readonly IMediaFileService _mediaFileService;
        private readonly IEpisodeService _episodeService;
        private readonly ICustomFormatCalculationService _formatService;
        private readonly Logger _logger;

        public LanguageSlotService(IAdditionalEpisodeFileRepository additionalEpisodeFileRepository,
                                   IMediaFileService mediaFileService,
                                   IEpisodeService episodeService,
                                   ICustomFormatCalculationService formatService,
                                   Logger logger)
        {
            _additionalEpisodeFileRepository = additionalEpisodeFileRepository;
            _mediaFileService = mediaFileService;
            _episodeService = episodeService;
            _formatService = formatService;
            _logger = logger;
        }

        // All files (primary and additional) per episode id.
        public Dictionary<int, List<EpisodeFile>> GetEpisodeFiles(Series series, List<Episode> episodes)
        {
            var episodeIds = episodes.Select(e => e.Id).Distinct().ToList();

            // Read the primary file from the DB, the given episodes can be stale or already a language slot view
            var primaryFileIds = _episodeService.GetEpisodes(episodeIds).ToDictionary(e => e.Id, e => e.EpisodeFileId);
            var links = _additionalEpisodeFileRepository.GetByEpisodeIds(episodeIds);

            var fileIds = primaryFileIds.Values.Where(id => id > 0)
                                  .Concat(links.Select(l => l.EpisodeFileId))
                                  .Distinct()
                                  .ToList();

            var files = fileIds.Any()
                ? _mediaFileService.GetFiles(fileIds).ToDictionary(f => f.Id)
                : new Dictionary<int, EpisodeFile>();

            foreach (var file in files.Values)
            {
                file.Series = new LazyLoaded<Series>(series);
            }

            var result = new Dictionary<int, List<EpisodeFile>>();

            foreach (var episode in episodes)
            {
                if (result.ContainsKey(episode.Id))
                {
                    continue;
                }

                var ids = new List<int>();

                if (primaryFileIds.TryGetValue(episode.Id, out var primaryFileId) && primaryFileId > 0)
                {
                    ids.Add(primaryFileId);
                }

                ids.AddRange(links.Where(l => l.EpisodeId == episode.Id).Select(l => l.EpisodeFileId));

                result[episode.Id] = ids.Distinct()
                                        .Where(files.ContainsKey)
                                        .Select(id => files[id])
                                        .ToList();
            }

            return result;
        }

        public List<Language> GetSlots(LocalEpisode localEpisode)
        {
            return LanguageSlotHelper.GetSlots(localEpisode);
        }

        public void ApplySlotView(RemoteEpisode remoteEpisode)
        {
            var series = remoteEpisode.Series;

            if (!series.IsMultiLanguage() || remoteEpisode.Episodes == null || !remoteEpisode.Episodes.Any())
            {
                return;
            }

            var slots = LanguageSlotHelper.GetSlots(series, remoteEpisode.Languages);

            if (!slots.Any())
            {
                // Rejected by WantedLanguagesSpecification
                return;
            }

            remoteEpisode.Episodes = CreateSlotView(series, remoteEpisode.Episodes, slots);
        }

        public void ApplySlotView(LocalEpisode localEpisode)
        {
            var series = localEpisode.Series;

            if (!series.IsMultiLanguage() || localEpisode.Episodes == null || !localEpisode.Episodes.Any())
            {
                return;
            }

            var slots = GetSlots(localEpisode);

            if (!slots.Any())
            {
                return;
            }

            localEpisode.Episodes = CreateSlotView(series, localEpisode.Episodes, slots);
        }

        public List<EpisodeFile> GetFilesToReplace(LocalEpisode localEpisode)
        {
            var series = localEpisode.Series;
            var newSlots = GetSlots(localEpisode);
            var profile = series.QualityProfile.Value;
            var newFile = new EpisodeFile { Quality = localEpisode.Quality };
            var newScore = localEpisode.CustomFormatScore;

            var existing = GetEpisodeFiles(series, localEpisode.Episodes)
                .SelectMany(kvp => kvp.Value)
                .GroupBy(f => f.Id)
                .Select(g => g.First())
                .ToList();

            var toReplace = new List<EpisodeFile>();

            foreach (var file in existing)
            {
                var fileSlots = LanguageSlotHelper.GetSlots(series, file);

                if (!LanguageSlotHelper.CoversAll(newSlots, fileSlots))
                {
                    _logger.Debug("Keeping {0}, it fills language slot(s) the new file does not: {1}", file, string.Join(", ", fileSlots.Except(newSlots)));
                    continue;
                }

                if (Compare(profile, newFile, newScore, file, Score(profile, file, series)) < 0)
                {
                    _logger.Debug("Keeping {0}, it is better than the new file for its language slot(s)", file);
                    continue;
                }

                toReplace.Add(file);
            }

            return toReplace;
        }

        public Dictionary<int, List<int>> GetAdditionalEpisodeFileIds(int seriesId)
        {
            return _additionalEpisodeFileRepository.GetBySeries(seriesId)
                                                   .GroupBy(l => l.EpisodeId)
                                                   .ToDictionary(g => g.Key, g => g.Select(l => l.EpisodeFileId).ToList());
        }

        public void HandleAsync(SeriesDeletedEvent message)
        {
            _additionalEpisodeFileRepository.DeleteForSeriesIds(message.Series.Select(s => s.Id).ToList());
        }

        // Turning the feature off (zero or one wanted language) keeps one file per episode: the primary file,
        // unless one language is still wanted and only an additional file has it, then that file is kept instead.
        // The other files stay on disk, they are only unlinked and removed from the database.
        public void Handle(SeriesEditedEvent message)
        {
            if (!message.OldSeries.IsMultiLanguage() || message.Series.IsMultiLanguage())
            {
                return;
            }

            var series = message.Series;
            var links = _additionalEpisodeFileRepository.GetBySeries(series.Id);

            if (!links.Any())
            {
                return;
            }

            _logger.Info("{0} no longer keeps a file per language, unlinking {1} additional file(s). The files are kept on disk.", series, links.Count);

            _additionalEpisodeFileRepository.DeleteMany(links);

            var episodes = _episodeService.GetEpisodeBySeries(series.Id);
            var replacedPrimaryFileIds = KeepFilesForRemainingLanguage(series, episodes, links);

            // A file can still be the primary file of another episode (multi-episode file)
            var primaryFileIds = episodes.Select(e => e.EpisodeFileId)
                                         .Where(id => id > 0)
                                         .ToHashSet();

            var unlinkedFileIds = links.Select(l => l.EpisodeFileId)
                                       .Concat(replacedPrimaryFileIds)
                                       .Distinct()
                                       .Where(id => !primaryFileIds.Contains(id))
                                       .ToList();

            if (!unlinkedFileIds.Any())
            {
                return;
            }

            foreach (var file in _mediaFileService.GetFiles(unlinkedFileIds))
            {
                file.Series = new LazyLoaded<Series>(series);

                // NoLinkedEpisodes only removes the database record (and extra file records), nothing is deleted from disk
                _mediaFileService.Delete(file, DeleteMediaFileReason.NoLinkedEpisodes);
            }
        }

        // When exactly one language is still wanted, make sure each episode keeps a file with that language if it has one.
        // Returns the ids of the primary files that were replaced.
        private List<int> KeepFilesForRemainingLanguage(Series series, List<Episode> episodes, List<AdditionalEpisodeFile> links)
        {
            var replaced = new List<int>();
            var remaining = LanguageSlotHelper.GetWantedLanguages(series);

            if (remaining.Count != 1)
            {
                return replaced;
            }

            var language = remaining.Single();
            var linksByEpisode = links.ToLookup(l => l.EpisodeId, l => l.EpisodeFileId);
            var linkedEpisodes = episodes.Where(e => linksByEpisode.Contains(e.Id)).ToList();

            var files = _mediaFileService.GetFiles(linkedEpisodes.Select(e => e.EpisodeFileId)
                                                                 .Where(id => id > 0)
                                                                 .Concat(links.Select(l => l.EpisodeFileId))
                                                                 .Distinct())
                                         .ToDictionary(f => f.Id);

            var qualityProfile = series.QualityProfile?.Value;
            var updated = new List<Episode>();

            foreach (var episode in linkedEpisodes)
            {
                if (files.TryGetValue(episode.EpisodeFileId, out var primary) && HasLanguage(primary, language))
                {
                    continue;
                }

                var candidates = linksByEpisode[episode.Id]
                    .Where(files.ContainsKey)
                    .Select(id => files[id])
                    .Where(f => HasLanguage(f, language))
                    .ToList();

                if (!candidates.Any())
                {
                    continue;
                }

                var keep = qualityProfile == null
                    ? candidates.MaxBy(f => f.DateAdded)
                    : candidates.OrderByDescending(f => f.Quality, new QualityModelComparer(qualityProfile))
                                .ThenByDescending(f => f.DateAdded)
                                .First();

                _logger.Debug("Keeping {0} file {1} for episode {2} instead of file {3}", language, keep.Id, episode.Id, episode.EpisodeFileId);

                if (episode.EpisodeFileId > 0)
                {
                    replaced.Add(episode.EpisodeFileId);
                }

                episode.EpisodeFileId = keep.Id;
                updated.Add(episode);
            }

            if (updated.Any())
            {
                _episodeService.UpdateEpisodes(updated);
            }

            return replaced;
        }

        private static bool HasLanguage(EpisodeFile file, Language language)
        {
            return LanguageSlotHelper.GetFileLanguages(file).Contains(language);
        }

        // Builds copies of the episodes where EpisodeFileId/EpisodeFile point at the file the release competes with
        // for its language slot(s), so the existing upgrade/cutoff/proper specifications work unchanged.
        // The file is the best file of the weakest target slot: a release is wanted if it improves at least one slot.
        // If any target slot has no file the episode is treated as missing.
        private List<Episode> CreateSlotView(Series series, List<Episode> episodes, List<Language> slots)
        {
            var filesByEpisode = GetEpisodeFiles(series, episodes);
            var profile = series.QualityProfile.Value;
            var result = new List<Episode>();

            foreach (var episode in episodes)
            {
                var files = filesByEpisode.GetValueOrDefault(episode.Id) ?? new List<EpisodeFile>();
                var comparisonFile = SelectComparisonFile(series, profile, slots, files);
                var view = episode.ShallowClone();

                view.EpisodeFileId = comparisonFile?.Id ?? 0;
                view.EpisodeFile = new LazyLoaded<EpisodeFile>(comparisonFile);

                _logger.Trace("Language slot(s) {0} for {1}: comparing against {2}", string.Join(", ", slots), episode, comparisonFile?.ToString() ?? "nothing (slot missing)");

                result.Add(view);
            }

            return result;
        }

        private EpisodeFile SelectComparisonFile(Series series, Profiles.Qualities.QualityProfile profile, List<Language> slots, List<EpisodeFile> files)
        {
            EpisodeFile weakest = null;
            var weakestScore = 0;

            foreach (var slot in slots)
            {
                var covering = files.Where(f => LanguageSlotHelper.GetSlots(series, f).Contains(slot)).ToList();

                if (!covering.Any())
                {
                    return null;
                }

                EpisodeFile best = null;
                var bestScore = 0;

                foreach (var file in covering)
                {
                    var score = Score(profile, file, series);

                    if (best == null || Compare(profile, file, score, best, bestScore) > 0)
                    {
                        best = file;
                        bestScore = score;
                    }
                }

                if (weakest == null || Compare(profile, best, bestScore, weakest, weakestScore) < 0)
                {
                    weakest = best;
                    weakestScore = bestScore;
                }
            }

            return weakest;
        }

        private int Score(Profiles.Qualities.QualityProfile profile, EpisodeFile file, Series series)
        {
            return profile.CalculateCustomFormatScore(_formatService.ParseCustomFormat(file, series) ?? new List<CustomFormat>());
        }

        private static int Compare(Profiles.Qualities.QualityProfile profile, EpisodeFile left, int leftScore, EpisodeFile right, int rightScore)
        {
            var qualityCompare = new QualityModelComparer(profile).Compare(left.Quality, right.Quality);

            return qualityCompare != 0 ? qualityCompare : leftScore.CompareTo(rightScore);
        }
    }
}
