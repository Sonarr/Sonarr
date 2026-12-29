using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.AutoTagging;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Lifecycle;
using NzbDrone.Core.Messaging;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Tv.Commands;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.Tv
{
    public interface ISeriesService
    {
        Series GetSeries(int seriesId);
        List<Series> GetSeries(IEnumerable<int> seriesIds);
        List<Series> FindSeries(IEnumerable<int> seriesIds);
        Series AddSeries(Series newSeries);
        List<Series> AddSeries(List<Series> newSeries);
        Series FindByTvdbId(int tvdbId);
        List<Series> FindByTvRageId(int tvRageId);
        List<Series> FindByImdbId(string imdbId);
        List<Series> FindByTmdbId(int tmdbId);
        List<Series> FindAllByTitle(string title);
        List<Series> FindAllByTitle(string title, int year);
        List<Series> FindAllByEnglishTitle(string title);
        List<Series> FindAllByEnglishTitle(string title, int year);
        Series FindByTitleInexact(string title);
        Series FindByPath(string path);
        void DeleteSeries(List<int> seriesIds, bool deleteFiles, bool addImportListExclusion);
        List<Series> GetAllSeries();
        List<Series> GetSeriesByStatus(SeriesStatusType status);
        Dictionary<int, int> AllSeriesTvdbIds();
        Dictionary<int, string> GetAllSeriesPaths();
        Dictionary<int, List<int>> GetAllSeriesTags();
        List<Series> AllForTag(int tagId);
        Dictionary<int, int> GetAllSeriesQualityProfiles();
        Series UpdateSeries(Series series, bool updateEpisodesToMatchSeason = true, bool publishUpdatedEvent = true);
        List<Series> UpdateSeries(List<Series> series, bool moveFiles);
        Series UpdateSeries(Series series, string sourcePath, string destinationPath, bool moveFiles);
        bool SeriesPathExists(string folder);
        void RemoveAddOptions(Series series);
        bool UpdateAutoTaggingTags(Series series);
        void UpdateTags(List<Series> series);
    }

    public class SeriesService : ISeriesService, IHandle<ApplicationStartedEvent>
    {
        private readonly ISeriesRepository _seriesRepository;
        private readonly ISeriesTranslationService _seriesTranslationService;
        private readonly IEventAggregator _eventAggregator;
        private readonly IEpisodeService _episodeService;
        private readonly IBuildSeriesPaths _seriesPathBuilder;
        private readonly IAutoTaggingService _autoTaggingService;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly Logger _logger;

        public SeriesService(ISeriesRepository seriesRepository,
                             ISeriesTranslationService seriesTranslationService,
                             IEventAggregator eventAggregator,
                             IEpisodeService episodeService,
                             IBuildSeriesPaths seriesPathBuilder,
                             IAutoTaggingService autoTaggingService,
                             IManageCommandQueue commandQueueManager,
                             Logger logger)
        {
            _seriesRepository = seriesRepository;
            _seriesTranslationService = seriesTranslationService;
            _eventAggregator = eventAggregator;
            _episodeService = episodeService;
            _seriesPathBuilder = seriesPathBuilder;
            _autoTaggingService = autoTaggingService;
            _commandQueueManager = commandQueueManager;
            _logger = logger;
        }

        public Series GetSeries(int seriesId)
        {
            return _seriesRepository.Get(seriesId);
        }

        public List<Series> GetSeries(IEnumerable<int> seriesIds)
        {
            return _seriesRepository.Get(seriesIds).ToList();
        }

        public List<Series> FindSeries(IEnumerable<int> seriesIds)
        {
            return _seriesRepository.FindByIds(seriesIds.ToList());
        }

        public Series AddSeries(Series newSeries)
        {
            _seriesRepository.Insert(newSeries);

            // Store translations before publishing the event so the series can be matched by its English title before the first refresh
            _seriesTranslationService.AddTranslations(new List<Series> { newSeries });

            _eventAggregator.PublishEvent(new SeriesAddedEvent(GetSeries(newSeries.Id)));

            return newSeries;
        }

        public List<Series> AddSeries(List<Series> newSeries)
        {
            _seriesRepository.InsertMany(newSeries);
            _seriesTranslationService.AddTranslations(newSeries);
            _eventAggregator.PublishEvent(new SeriesImportedEvent(newSeries.Select(s => s.Id).ToList()));

            return newSeries;
        }

        public Series FindByTvdbId(int tvRageId)
        {
            return _seriesRepository.FindByTvdbId(tvRageId);
        }

        public List<Series> FindByTvRageId(int tvRageId)
        {
            return _seriesRepository.FindByTvRageId(tvRageId);
        }

        public List<Series> FindByImdbId(string imdbId)
        {
            return _seriesRepository.FindByImdbId(imdbId);
        }

        public List<Series> FindByTmdbId(int tmdbId)
        {
            return _seriesRepository.FindByTmdbId(tmdbId);
        }

        public List<Series> FindAllByTitle(string title)
        {
            return _seriesRepository.FindAllByTitle(title.CleanSeriesTitle());
        }

        public List<Series> FindAllByEnglishTitle(string title)
        {
            var translations = _seriesTranslationService.FindByTitle(title.CleanSeriesTitle(), Language.English);

            return FindSeriesByTranslations(translations);
        }

        public List<Series> FindAllByEnglishTitle(string title, int year)
        {
            return FindAllByEnglishTitle(title).Where(s => s.Year == year).ToList();
        }

        public Series FindByTitleInexact(string title)
        {
            // find any series clean title within the provided release title
            var cleanTitle = title.CleanSeriesTitle();
            var list = _seriesRepository.FindByTitleInexact(cleanTitle);
            var englishTranslations = _seriesTranslationService.FindByTitleInexact(cleanTitle, Language.English);

            list.AddRange(FindSeriesByTranslations(englishTranslations.Where(t => list.All(s => s.Id != t.SeriesId))));

            if (!list.Any())
            {
                // no series matched
                return null;
            }

            if (list.Count == 1)
            {
                // return the first series if there is only one
                return list.Single();
            }

            var englishTitles = englishTranslations.ToLookup(t => t.SeriesId, t => t.CleanTitle);

            // build ordered list of series by position in the search string
            var query =
                list.SelectMany(series => new[] { series.CleanTitle, series.CleanOriginalTitle, englishTitles[series.Id].FirstOrDefault() }
                        .Select((t, i) => new { title = t, priority = i })
                        .Where(t => t.title.IsNotNullOrWhiteSpace())
                        .Select(t => new
                        {
                            position = cleanTitle.IndexOf(t.title, StringComparison.Ordinal),
                            length = t.title.Length,
                            priority = t.priority,
                            series = series
                        }))
                    .Where(s => s.position >= 0)
                    .ToList()
                    .OrderBy(s => s.position)
                    .ThenByDescending(s => s.length)
                    .ThenBy(s => s.priority)
                    .ToList();

            // get the leftmost series that is the longest
            // series are usually the first thing in release title, so we select the leftmost and longest match,
            // preferring title over original title over English title when they are the same
            var match = query.First().series;

            if (query.Skip(1).Any(s => s.position == query[0].position && s.length == query[0].length && s.priority == query[0].priority && s.series != match))
            {
                _logger.Debug("Multiple series equally match title {0}, unable to select one", title);
                return null;
            }

            _logger.Debug("Multiple series matched {0} from title {1}", match.Title, title);
            foreach (var entry in list)
            {
                _logger.Debug("Multiple series match candidate: {0} cleantitle: {1}", entry.Title, entry.CleanTitle);
            }

            return match;
        }

        public Series FindByPath(string path)
        {
            return _seriesRepository.FindByPath(path);
        }

        public List<Series> FindAllByTitle(string title, int year)
        {
            return _seriesRepository.FindAllByTitle(title.CleanSeriesTitle(), year);
        }

        public void DeleteSeries(List<int> seriesIds, bool deleteFiles, bool addImportListExclusion)
        {
            var series = _seriesRepository.Get(seriesIds).ToList();
            _seriesRepository.DeleteMany(seriesIds);
            _eventAggregator.PublishEvent(new SeriesDeletedEvent(series, deleteFiles, addImportListExclusion));
        }

        public List<Series> GetAllSeries()
        {
            return _seriesRepository.All().ToList();
        }

        public List<Series> GetSeriesByStatus(SeriesStatusType status)
        {
            return _seriesRepository.FindByStatus(status);
        }

        public Dictionary<int, int> AllSeriesTvdbIds()
        {
            return _seriesRepository.AllSeriesTvdbIds();
        }

        public Dictionary<int, string> GetAllSeriesPaths()
        {
            return _seriesRepository.AllSeriesPaths();
        }

        public Dictionary<int, List<int>> GetAllSeriesTags()
        {
            return _seriesRepository.AllSeriesTags();
        }

        public Dictionary<int, int> GetAllSeriesQualityProfiles()
        {
            return _seriesRepository.AllSeriesQualityProfiles();
        }

        public List<Series> AllForTag(int tagId)
        {
            return GetAllSeries().Where(s => s.Tags.Contains(tagId))
                                 .ToList();
        }

        // updateEpisodesToMatchSeason is an override for EpisodeMonitoredService to use so a change via Season pass doesn't get nuked by the seasons loop.
        // TODO: Remove when seasons are split from series (or we come up with a better way to address this)
        public Series UpdateSeries(Series series, bool updateEpisodesToMatchSeason = true, bool publishUpdatedEvent = true)
        {
            var storedSeries = GetSeries(series.Id);

            var episodeMonitoredChanged = false;

            if (updateEpisodesToMatchSeason)
            {
                foreach (var season in series.Seasons)
                {
                    var storedSeason = storedSeries.Seasons.FirstOrDefault(s => s.SeasonNumber == season.SeasonNumber);

                    if (storedSeason != null && season.Monitored != storedSeason.Monitored)
                    {
                        _episodeService.SetEpisodeMonitoredBySeason(series.Id, season.SeasonNumber, season.Monitored);
                        episodeMonitoredChanged = true;
                    }
                }
            }

            // Never update AddOptions when updating a series, keep it the same as the existing stored series.
            series.AddOptions = storedSeries.AddOptions;
            UpdateAutoTaggingTags(series);

            var updatedSeries = _seriesRepository.Update(series);
            if (publishUpdatedEvent)
            {
                _eventAggregator.PublishEvent(new SeriesEditedEvent(updatedSeries, storedSeries, episodeMonitoredChanged));
            }

            return updatedSeries;
        }

        public List<Series> UpdateSeries(List<Series> series, bool moveFiles)
        {
            _logger.Debug("Updating {0} series", series.Count);

            var pendingMoveSeriesIds = GetSeriesIdsWithPendingMove();
            var moveQueue = new List<BulkMoveSeries>();
            string destinationRootFolder = null;

            foreach (var s in series)
            {
                _logger.Trace("Updating: {0}", s.Title);

                if (!s.RootFolderPath.IsNullOrWhiteSpace())
                {
                    if (pendingMoveSeriesIds.Contains(s.Id))
                    {
                        _logger.Warn("Series '{0}' is already being moved from {1} to {2}, skipping path update.", s.Title, s.Path, s.PendingPath);
                    }
                    else
                    {
                        var updatedPath = _seriesPathBuilder.BuildPath(s, !moveFiles);

                        if (moveFiles)
                        {
                            s.PendingPath = updatedPath;
                            moveQueue.Add(new BulkMoveSeries { SeriesId = s.Id, SourcePath = s.Path });
                            destinationRootFolder = s.RootFolderPath;

                            _logger.Trace("Path for '{0}' will be updated from {1} to {2} after files are moved successfully", s.Title, s.Path, updatedPath);
                        }
                        else
                        {
                            s.Path = updatedPath;
                            s.PendingPath = null;

                            _logger.Trace("Changing path for {0} to {1}", s.Title, s.Path);
                        }
                    }
                }
                else
                {
                    _logger.Trace("Not changing path for: {0}", s.Title);
                }

                UpdateAutoTaggingTags(s);
            }

            _seriesRepository.UpdateMany(series);
            _logger.Debug("{0} series updated", series.Count);
            _eventAggregator.PublishEvent(new SeriesBulkEditedEvent(series));

            if (moveQueue.Any())
            {
                _commandQueueManager.Push(new BulkMoveSeriesCommand
                {
                    DestinationRootFolder = destinationRootFolder,
                    Series = moveQueue
                });
            }

            return series;
        }

        public Series UpdateSeries(Series series, string sourcePath, string destinationPath, bool moveFiles)
        {
            var queueMove = false;

            if (GetSeriesIdsWithPendingMove().Contains(series.Id))
            {
                series.Path = sourcePath;

                _logger.Warn("Series '{0}' is already being moved from {1} to {2}, skipping path update.", series.Title, series.Path, series.PendingPath);
            }
            else if (moveFiles)
            {
                series.Path = sourcePath;
                series.PendingPath = destinationPath;
                queueMove = true;

                _logger.Trace("Path for '{0}' will be updated from {1} to {2} after files are moved successfully", series.Title, series.Path, destinationPath);
            }
            else
            {
                series.Path = destinationPath;
                series.PendingPath = null;

                _logger.Trace("Changing path for {0} to {1}", series.Title, series.Path);
            }

            var updatedSeries = UpdateSeries(series, true, true);

            if (queueMove)
            {
                _commandQueueManager.Push(new MoveSeriesCommand
                {
                    SeriesId = series.Id,
                    SourcePath = sourcePath,
                    DestinationPath = destinationPath
                },
                    trigger: CommandTrigger.Manual);
            }

            return updatedSeries;
        }

        private HashSet<int> GetSeriesIdsWithPendingMove()
        {
            var seriesIds = new HashSet<int>();

            foreach (var command in _commandQueueManager.All())
            {
                if (command.Status is not (CommandStatus.Queued or CommandStatus.Started))
                {
                    continue;
                }

                if (command.Body is MoveSeriesCommand moveCommand)
                {
                    seriesIds.Add(moveCommand.SeriesId);
                }
                else if (command.Body is BulkMoveSeriesCommand bulkCommand)
                {
                    foreach (var m in bulkCommand.Series)
                    {
                        seriesIds.Add(m.SeriesId);
                    }
                }
            }

            return seriesIds;
        }

        [EventHandleOrder(EventHandleOrder.Last)]
        public void Handle(ApplicationStartedEvent message)
        {
            ClearStalePendingPaths();
        }

        private void ClearStalePendingPaths()
        {
            var seriesWithPendingPath = _seriesRepository.All()
                .Where(s => s.PendingPath.IsNotNullOrWhiteSpace())
                .ToList();

            if (seriesWithPendingPath.Empty())
            {
                return;
            }

            var pendingMoveSeriesIds = GetSeriesIdsWithPendingMove();
            var staleSeries = seriesWithPendingPath.Where(s => !pendingMoveSeriesIds.Contains(s.Id)).ToList();

            if (staleSeries.Empty())
            {
                return;
            }

            foreach (var series in staleSeries)
            {
                _logger.Warn("Series '{0}' has a stale PendingPath ({1}) left over from an interrupted move, clearing it.", series.Title, series.PendingPath);
                series.PendingPath = null;
            }

            _seriesRepository.SetFields(staleSeries, s => s.PendingPath);
        }

        public bool SeriesPathExists(string folder)
        {
            return _seriesRepository.SeriesPathExists(folder);
        }

        public void RemoveAddOptions(Series series)
        {
            _seriesRepository.SetFields(series, s => s.AddOptions);
        }

        public bool UpdateAutoTaggingTags(Series series)
        {
            _logger.Trace("Updating tags for {0}", series);

            var tagsAdded = new HashSet<int>();
            var tagsRemoved = new HashSet<int>();
            var changes = _autoTaggingService.GetTagChanges(series);

            foreach (var tag in changes.TagsToRemove)
            {
                if (series.Tags.Contains(tag))
                {
                    series.Tags.Remove(tag);
                    tagsRemoved.Add(tag);
                }
            }

            foreach (var tag in changes.TagsToAdd)
            {
                if (!series.Tags.Contains(tag))
                {
                    series.Tags.Add(tag);
                    tagsAdded.Add(tag);
                }
            }

            if (tagsAdded.Any() || tagsRemoved.Any())
            {
                _logger.Debug("Updated tags for '{0}'. Added: {1}, Removed: {2}", series.Title, tagsAdded.Count, tagsRemoved.Count);

                return true;
            }

            _logger.Debug("Tags not updated for '{0}'", series.Title);

            return false;
        }

        public void UpdateTags(List<Series> series)
        {
            if (series.Count == 0)
            {
                return;
            }

            _seriesRepository.SetFields(series, s => s.Tags);
            _eventAggregator.PublishEvent(new SeriesBulkEditedEvent(series));
        }

        private List<Series> FindSeriesByTranslations(IEnumerable<SeriesTranslation> translations)
        {
            var seriesIds = translations.Select(t => t.SeriesId).Distinct().ToList();

            return seriesIds.Any() ? _seriesRepository.FindByIds(seriesIds) : new List<Series>();
        }
    }
}
