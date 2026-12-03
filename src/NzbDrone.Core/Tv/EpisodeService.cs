using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.Tv
{
    public interface IEpisodeService
    {
        Episode GetEpisode(int id);
        List<Episode> GetEpisodes(IEnumerable<int> ids);
        Episode FindEpisode(int seriesId, int seasonNumber, int episodeNumber);
        Episode FindEpisode(int seriesId, int absoluteEpisodeNumber);
        Episode FindEpisodeByTitle(int seriesId, int seasonNumber, string releaseTitle);
        List<Episode> FindEpisodesBySceneNumbering(int seriesId, int seasonNumber, int episodeNumber);
        List<Episode> FindEpisodesBySceneNumbering(int seriesId, int sceneAbsoluteEpisodeNumber);
        Episode FindEpisode(int seriesId, string date, int? part);
        List<Episode> GetEpisodeBySeries(int seriesId);
        List<Episode> GetEpisodesBySeries(List<int> seriesIds);
        List<Episode> GetEpisodesBySeason(int seriesId, int seasonNumber);
        List<Episode> GetEpisodesBySceneSeason(int seriesId, int sceneSeasonNumber);
        List<Episode> EpisodesWithFiles(int seriesId);
        PagingSpec<Episode> EpisodesWithoutFiles(PagingSpec<Episode> pagingSpec, bool includeSpecials, HashSet<int> seriesTags = null);
        List<Episode> GetEpisodesByFileId(int episodeFileId);
        void UpdateEpisode(Episode episode);
        void SetEpisodeMonitored(int episodeId, bool monitored);
        void SetMonitored(IEnumerable<int> ids, bool monitored);
        void UpdateEpisodes(List<Episode> episodes);
        void UpdateLastSearchTime(List<Episode> episodes);
        List<Episode> EpisodesBetweenDates(DateTime start, DateTime end, bool includeUnmonitored, bool includeSpecials);
        void InsertMany(List<Episode> episodes);
        void UpdateMany(List<Episode> episodes);
        void DeleteMany(List<Episode> episodes);
        void SetEpisodeMonitoredBySeason(int seriesId, int seasonNumber, bool monitored);
        List<int> SetEpisodeMonitoredBySeries(int seriesId, MonitorTypes monitor, int firstSeason, int lastSeason);
    }

    public class EpisodeService : IEpisodeService,
                                  IHandle<EpisodeFileDeletedEvent>,
                                  IHandle<EpisodeFileAddedEvent>,
                                  IHandleAsync<SeriesDeletedEvent>,
                                  IHandleAsync<SeriesScannedEvent>
    {
        private readonly IEpisodeRepository _episodeRepository;
        private readonly IAdditionalEpisodeFileRepository _additionalEpisodeFileRepository;
        private readonly ILanguageSlotStatusService _languageSlotStatusService;
        private readonly IConfigService _configService;
        private readonly ICached<HashSet<int>> _cache;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public EpisodeService(IEpisodeRepository episodeRepository, IAdditionalEpisodeFileRepository additionalEpisodeFileRepository, ILanguageSlotStatusService languageSlotStatusService, IConfigService configService, ICacheManager cacheManager, IEventAggregator eventAggregator, Logger logger)
        {
            _episodeRepository = episodeRepository;
            _additionalEpisodeFileRepository = additionalEpisodeFileRepository;
            _languageSlotStatusService = languageSlotStatusService;
            _configService = configService;
            _eventAggregator = eventAggregator;
            _cache = cacheManager.GetCache<HashSet<int>>(GetType());
            _logger = logger;
        }

        public Episode GetEpisode(int id)
        {
            return _episodeRepository.Get(id);
        }

        public List<Episode> GetEpisodes(IEnumerable<int> ids)
        {
            return _episodeRepository.Get(ids).ToList();
        }

        public Episode FindEpisode(int seriesId, int seasonNumber, int episodeNumber)
        {
            return _episodeRepository.Find(seriesId, seasonNumber, episodeNumber);
        }

        public Episode FindEpisode(int seriesId, int absoluteEpisodeNumber)
        {
            return _episodeRepository.Find(seriesId, absoluteEpisodeNumber);
        }

        public List<Episode> FindEpisodesBySceneNumbering(int seriesId, int seasonNumber, int episodeNumber)
        {
            return _episodeRepository.FindEpisodesBySceneNumbering(seriesId, seasonNumber, episodeNumber);
        }

        public List<Episode> FindEpisodesBySceneNumbering(int seriesId, int sceneAbsoluteEpisodeNumber)
        {
            return _episodeRepository.FindEpisodesBySceneNumbering(seriesId, sceneAbsoluteEpisodeNumber);
        }

        public Episode FindEpisode(int seriesId, string date, int? part)
        {
            return FindOneByAirDate(seriesId, date, part);
        }

        public List<Episode> GetEpisodeBySeries(int seriesId)
        {
            return _episodeRepository.GetEpisodes(seriesId).ToList();
        }

        public List<Episode> GetEpisodesBySeries(List<int> seriesIds)
        {
            return _episodeRepository.GetEpisodesBySeriesIds(seriesIds).ToList();
        }

        public List<Episode> GetEpisodesBySeason(int seriesId, int seasonNumber)
        {
            return _episodeRepository.GetEpisodes(seriesId, seasonNumber);
        }

        public List<Episode> GetEpisodesBySceneSeason(int seriesId, int sceneSeasonNumber)
        {
            return _episodeRepository.GetEpisodesBySceneSeason(seriesId, sceneSeasonNumber);
        }

        public Episode FindEpisodeByTitle(int seriesId, int seasonNumber, string releaseTitle)
        {
            // TODO: can replace this search mechanism with something smarter/faster/better
            var normalizedReleaseTitle = Parser.Parser.NormalizeEpisodeTitle(releaseTitle);
            var cleanNormalizedReleaseTitle = Parser.Parser.CleanSeriesTitle(normalizedReleaseTitle);
            var episodes = _episodeRepository.GetEpisodes(seriesId, seasonNumber);

            var possibleMatches = episodes.SelectMany(
                episode => new[]
                {
                    new
                    {
                        Position = normalizedReleaseTitle.IndexOf(Parser.Parser.NormalizeEpisodeTitle(episode.Title), StringComparison.CurrentCultureIgnoreCase),
                        Length = Parser.Parser.NormalizeEpisodeTitle(episode.Title).Length,
                        Episode = episode
                    },
                    new
                    {
                        Position = cleanNormalizedReleaseTitle.IndexOf(Parser.Parser.CleanSeriesTitle(Parser.Parser.NormalizeEpisodeTitle(episode.Title)), StringComparison.CurrentCultureIgnoreCase),
                        Length = Parser.Parser.NormalizeEpisodeTitle(episode.Title).Length,
                        Episode = episode
                    }
                });

            var matches = possibleMatches
                                .Where(e => e.Episode.Title.Length > 0 && e.Position >= 0)
                                .OrderBy(e => e.Position)
                                .ThenByDescending(e => e.Length)
                                .ToList();

            if (matches.Any())
            {
                return matches.First().Episode;
            }

            return null;
        }

        public List<Episode> EpisodesWithFiles(int seriesId)
        {
            return _episodeRepository.EpisodesWithFiles(seriesId);
        }

        public PagingSpec<Episode> EpisodesWithoutFiles(PagingSpec<Episode> pagingSpec, bool includeSpecials, HashSet<int> seriesTags = null)
        {
            // Episodes of series with several wanted languages also count as missing while a language slot has no file
            var missingSlotEpisodeIds = _languageSlotStatusService.GetEpisodeIdsWithMissingSlots();

            return _episodeRepository.EpisodesWithoutFiles(pagingSpec, includeSpecials, seriesTags, missingSlotEpisodeIds);
        }

        public List<Episode> GetEpisodesByFileId(int episodeFileId)
        {
            var episodes = _episodeRepository.GetEpisodeByFileId(episodeFileId);

            // Episodes that use this file for an additional language slot
            var linkedEpisodeIds = _additionalEpisodeFileRepository.GetByEpisodeFileId(episodeFileId)?
                .Select(l => l.EpisodeId)
                .Except(episodes.Select(e => e.Id))
                .ToList();

            if (linkedEpisodeIds is { Count: > 0 })
            {
                episodes.AddRange(_episodeRepository.Get(linkedEpisodeIds));
            }

            return episodes;
        }

        public void UpdateEpisode(Episode episode)
        {
            _episodeRepository.Update(episode);
        }

        public void SetEpisodeMonitored(int episodeId, bool monitored)
        {
            var episode = _episodeRepository.Get(episodeId);
            _episodeRepository.SetMonitoredFlat(episode, monitored);

            _logger.Debug("Monitored flag for Episode:{0} was set to {1}", episodeId, monitored);

            _eventAggregator.PublishEvent(new SeriesEpisodesMonitoredChangedEvent([episode.SeriesId]));
        }

        public void SetMonitored(IEnumerable<int> ids, bool monitored)
        {
            var episodeIds = ids.ToList();

            _episodeRepository.SetMonitored(episodeIds, monitored);

            var seriesIds = _episodeRepository.Get(episodeIds).Select(e => e.SeriesId).Distinct().ToList();

            _eventAggregator.PublishEvent(new SeriesEpisodesMonitoredChangedEvent(seriesIds));
        }

        public void SetEpisodeMonitoredBySeason(int seriesId, int seasonNumber, bool monitored)
        {
            _episodeRepository.SetMonitoredBySeason(seriesId, seasonNumber, monitored);
        }

        public List<int> SetEpisodeMonitoredBySeries(int seriesId, MonitorTypes monitor, int firstSeason, int lastSeason)
        {
            return _episodeRepository.SetMonitored(seriesId, monitor, firstSeason, lastSeason);
        }

        public void UpdateEpisodes(List<Episode> episodes)
        {
            _episodeRepository.UpdateMany(episodes);
        }

        public void UpdateLastSearchTime(List<Episode> episodes)
        {
            _episodeRepository.SetFields(episodes, e => e.LastSearchTime);
        }

        public List<Episode> EpisodesBetweenDates(DateTime start, DateTime end, bool includeUnmonitored, bool includeSpecials)
        {
            var episodes = _episodeRepository.EpisodesBetweenDates(start.ToUniversalTime(), end.ToUniversalTime(), includeUnmonitored, includeSpecials);

            return episodes;
        }

        public void InsertMany(List<Episode> episodes)
        {
            _episodeRepository.InsertMany(episodes);
        }

        public void UpdateMany(List<Episode> episodes)
        {
            _episodeRepository.UpdateMany(episodes);
        }

        public void DeleteMany(List<Episode> episodes)
        {
            _episodeRepository.DeleteMany(episodes);
        }

        private Episode FindOneByAirDate(int seriesId, string date, int? part)
        {
            var episodes = _episodeRepository.Find(seriesId, date);

            if (!episodes.Any())
            {
                return null;
            }

            if (episodes.Count == 1)
            {
                return episodes.First();
            }

            _logger.Debug("Multiple episodes with the same air date were found, will exclude specials");

            var regularEpisodes = episodes.Where(e => e.SeasonNumber > 0).ToList();

            if (regularEpisodes.Count == 1 && !part.HasValue)
            {
                _logger.Debug("Left with one episode after excluding specials");
                return regularEpisodes.First();
            }
            else if (part.HasValue && part.Value <= regularEpisodes.Count)
            {
                var sortedEpisodes = regularEpisodes.OrderBy(e => e.SeasonNumber)
                                                               .ThenBy(e => e.EpisodeNumber)
                                                                .ToList();

                return sortedEpisodes[part.Value - 1];
            }

            throw new InvalidOperationException($"Multiple episodes with the same air date found. Date: {date}");
        }

        public void Handle(EpisodeFileDeletedEvent message)
        {
            var additionalLinks = _additionalEpisodeFileRepository.GetByEpisodeFileId(message.EpisodeFile.Id);

            if (additionalLinks is { Count: > 0 })
            {
                _logger.Debug("Detaching {0} additional language slot link(s) from file.", additionalLinks.Count);
                _additionalEpisodeFileRepository.DeleteMany(additionalLinks);
            }

            foreach (var episode in _episodeRepository.GetEpisodeByFileId(message.EpisodeFile.Id))
            {
                // If the episode still has another language slot file promote it to be the primary file
                var promote = _additionalEpisodeFileRepository.GetByEpisodeIds(new List<int> { episode.Id })?.FirstOrDefault();

                if (promote != null)
                {
                    _logger.Debug("Promoting file {0} to primary file for episode {1}.", promote.EpisodeFileId, episode.Id);
                    _additionalEpisodeFileRepository.Delete(promote);
                    _episodeRepository.SetFileId(episode, promote.EpisodeFileId);

                    continue;
                }

                _logger.Debug("Detaching episode {0} from file.", episode.Id);

                var unmonitorEpisodes = _configService.AutoUnmonitorPreviouslyDownloadedEpisodes;

                var unmonitorForReason = message.Reason != DeleteMediaFileReason.Upgrade &&
                                         message.Reason != DeleteMediaFileReason.ManualOverride &&
                                         message.Reason != DeleteMediaFileReason.MissingFromDisk;

                // If episode is being unlinked because it's missing from disk store it for
                if (message.Reason == DeleteMediaFileReason.MissingFromDisk && unmonitorEpisodes)
                {
                    lock (_cache)
                    {
                        var ids = _cache.Get(episode.SeriesId.ToString(), () => new HashSet<int>());

                        ids.Add(episode.Id);
                    }
                }

                _episodeRepository.ClearFileId(episode, unmonitorForReason && unmonitorEpisodes);
            }
        }

        public void Handle(EpisodeFileAddedEvent message)
        {
            var episodeFile = message.EpisodeFile;
            var series = episodeFile.Series is { IsLoaded: true } ? episodeFile.Series.Value : null;
            var currentFileIds = new Dictionary<int, int>();

            if (series != null && series.IsMultiLanguage())
            {
                // The episodes attached to the file can be stale (or a language slot view), use the current links
                currentFileIds = _episodeRepository.Get(episodeFile.Episodes.Value.Select(e => e.Id).Distinct())
                                                   .ToDictionary(e => e.Id, e => e.EpisodeFileId);
            }

            foreach (var episode in episodeFile.Episodes.Value)
            {
                if (currentFileIds.TryGetValue(episode.Id, out var currentFileId) && currentFileId > 0 && currentFileId != episodeFile.Id)
                {
                    // Keep the existing primary file, this file fills another language slot
                    episode.EpisodeFileId = currentFileId;

                    _additionalEpisodeFileRepository.Insert(new AdditionalEpisodeFile
                    {
                        SeriesId = episode.SeriesId,
                        EpisodeId = episode.Id,
                        EpisodeFileId = episodeFile.Id
                    });

                    _logger.Debug("Linking [{0}] > [{1}] as additional language slot file", episodeFile.RelativePath, episode);

                    continue;
                }

                _episodeRepository.SetFileId(episode, message.EpisodeFile.Id);

                lock (_cache)
                {
                    var ids = _cache.Find(episode.SeriesId.ToString());

                    if (ids?.Contains(episode.Id) == true)
                    {
                        ids.Remove(episode.Id);
                    }
                }

                _logger.Debug("Linking [{0}] > [{1}]", message.EpisodeFile.RelativePath, episode);
            }
        }

        public void HandleAsync(SeriesDeletedEvent message)
        {
            var episodes = _episodeRepository.GetEpisodesBySeriesIds(message.Series.Select(s => s.Id).ToList());
            _episodeRepository.DeleteMany(episodes);
        }

        public void HandleAsync(SeriesScannedEvent message)
        {
            lock (_cache)
            {
                var ids = _cache.Find(message.Series.Id.ToString());

                if (ids?.Any() == true)
                {
                    _episodeRepository.SetMonitored(ids, false);
                }

                _cache.Remove(message.Series.Id.ToString());
            }
        }
    }
}
