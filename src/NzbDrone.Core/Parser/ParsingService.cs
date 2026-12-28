using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.DataAugmentation.Scene;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Parser
{
    public interface IParsingService
    {
        Series GetSeries(string title);
        FindSeriesResult GetSeriesMatch(string title);
        RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, int tvdbId, int tvRageId, string imdbId, int tmdbId, SearchCriteriaBase searchCriteria = null);
        RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, Series series);
        RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, int seriesId, IEnumerable<int> episodeIds);
        List<Episode> GetEpisodes(ParsedEpisodeInfo parsedEpisodeInfo, Series series, bool sceneSource, SearchCriteriaBase searchCriteria = null);
        ParsedEpisodeInfo ParseSpecialEpisodeTitle(ParsedEpisodeInfo parsedEpisodeInfo, string releaseTitle, int tvdbId, int tvRageId, string imdbId, int tmdbId, SearchCriteriaBase searchCriteria = null);
        ParsedEpisodeInfo ParseSpecialEpisodeTitle(ParsedEpisodeInfo parsedEpisodeInfo, string releaseTitle, Series series);
    }

    public class ParsingService : IParsingService
    {
        private readonly IEpisodeService _episodeService;
        private readonly ISeriesService _seriesService;
        private readonly ISceneMappingService _sceneMappingService;
        private readonly Logger _logger;

        public ParsingService(IEpisodeService episodeService,
                              ISeriesService seriesService,
                              ISceneMappingService sceneMappingService,
                              Logger logger)
        {
            _episodeService = episodeService;
            _seriesService = seriesService;
            _sceneMappingService = sceneMappingService;
            _logger = logger;
        }

        public Series GetSeries(string title)
        {
            return GetSeriesMatch(title).Series;
        }

        public FindSeriesResult GetSeriesMatch(string title)
        {
            var ambiguousSeries = new List<Series>();
            var result = FindSeriesByTitle(title, ambiguousSeries);

            if (result.Series == null && ambiguousSeries.Any())
            {
                _logger.Debug("Title {0} matches multiple series: {1}", title, string.Join(", ", ambiguousSeries));
                result.AmbiguousSeries = ambiguousSeries;
            }

            return result;
        }

        private FindSeriesResult FindSeriesByTitle(string title, List<Series> ambiguousSeries)
        {
            var parsedEpisodeInfo = Parser.ParseTitle(title);
            var englishMatches = new List<Series>();

            if (parsedEpisodeInfo == null)
            {
                return CreateResult(FindByTitle(title, ambiguousSeries, englishMatches) ?? SelectEnglishMatch(englishMatches, ambiguousSeries), SeriesMatchType.Title);
            }

            var tvdbId = _sceneMappingService.FindTvdbId(parsedEpisodeInfo.SeriesTitle, parsedEpisodeInfo.ReleaseTitle, parsedEpisodeInfo.SeasonNumbers.FirstOrDefault(-1));

            if (tvdbId.HasValue)
            {
                return CreateResult(_seriesService.FindByTvdbId(tvdbId.Value), SeriesMatchType.Alias);
            }

            var series = FindByTitle(parsedEpisodeInfo.SeriesTitle, ambiguousSeries, englishMatches);

            if (series == null && englishMatches.Empty() && parsedEpisodeInfo.SeriesTitleInfo.AllTitles != null)
            {
                series = GetSeriesByAllTitles(parsedEpisodeInfo, ambiguousSeries, englishMatches);
            }

            if (series == null)
            {
                series = FindByTitle(parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear, parsedEpisodeInfo.SeriesTitleInfo.Year, ambiguousSeries, englishMatches);
            }

            if (series == null)
            {
                series = SelectEnglishMatch(englishMatches, ambiguousSeries);
            }

            return CreateResult(series, SeriesMatchType.Title);
        }

        private static FindSeriesResult CreateResult(Series series, SeriesMatchType matchType)
        {
            return new FindSeriesResult(series, series == null ? SeriesMatchType.Unknown : matchType);
        }

        private Series GetSeriesByAllTitles(ParsedEpisodeInfo parsedEpisodeInfo, List<Series> ambiguousSeries, List<Series> englishMatches)
        {
            var year = parsedEpisodeInfo.SeriesTitleInfo.Year;
            Series foundSeries = null;
            int? foundTvdbId = null;
            var titleEnglishMatches = new List<Series>();

            // Match each title individually, they must all resolve to the same tvdbid
            foreach (var title in parsedEpisodeInfo.SeriesTitleInfo.AllTitles)
            {
                Series series = null;

                if (year > 0)
                {
                    series = FindByTitle(title, year, ambiguousSeries, titleEnglishMatches);

                    // Fall back to title + year being part of the title, this will allow
                    // matching series with the same name that include the year in the title.
                    if (series == null)
                    {
                        series = FindByTitle($"{title} {year}", ambiguousSeries, titleEnglishMatches);
                    }
                }
                else
                {
                    series = FindByTitle(title, ambiguousSeries, titleEnglishMatches);
                }

                var tvdbId = series?.TvdbId;

                if (series == null)
                {
                    tvdbId = _sceneMappingService.FindTvdbId(title, parsedEpisodeInfo.ReleaseTitle, parsedEpisodeInfo.SeasonNumbers.FirstOrDefault(-1));
                }

                if (!tvdbId.HasValue)
                {
                    _logger.Trace("Title {0} not matching any series.", title);
                    continue;
                }

                if (foundTvdbId.HasValue && tvdbId != foundTvdbId)
                {
                    _logger.Trace("Title {0} both matches tvdbid {1} and {2}, no series selected.", parsedEpisodeInfo.SeriesTitle, foundTvdbId, tvdbId);
                    return null;
                }

                if (foundSeries == null)
                {
                    foundSeries = series;
                }

                foundTvdbId = tvdbId;
            }

            if (!foundTvdbId.HasValue)
            {
                englishMatches.AddRange(titleEnglishMatches);
            }

            if (foundSeries == null && foundTvdbId.HasValue)
            {
                foundSeries = _seriesService.FindByTvdbId(foundTvdbId.Value);
            }

            return foundSeries;
        }

        private Series GetSeriesAliasTitleAndYear(ParsedEpisodeInfo parsedEpisodeInfo)
        {
            var year = parsedEpisodeInfo.SeriesTitleInfo.Year;
            var titleWithoutyear = parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear;
            var tvdbId = _sceneMappingService.FindTvdbId(titleWithoutyear, parsedEpisodeInfo.ReleaseTitle, parsedEpisodeInfo.SeasonNumbers.FirstOrDefault(-1));

            if (tvdbId.HasValue)
            {
                var series = _seriesService.FindByTvdbId(tvdbId.Value);

                if (series != null && series.Year == year)
                {
                    return series;
                }
            }

            return null;
        }

        public RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, int tvdbId, int tvRageId, string imdbId, int tmdbId, SearchCriteriaBase searchCriteria = null)
        {
            return Map(parsedEpisodeInfo, tvdbId, tvRageId, imdbId, tmdbId, null, searchCriteria);
        }

        public RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, Series series)
        {
            return Map(parsedEpisodeInfo, 0, 0, null, 0, series, null);
        }

        public RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, int seriesId, IEnumerable<int> episodeIds)
        {
            return new RemoteEpisode
                   {
                       ParsedEpisodeInfo = parsedEpisodeInfo,
                       Series = _seriesService.GetSeries(seriesId),
                       Episodes = _episodeService.GetEpisodes(episodeIds)
                   };
        }

        private RemoteEpisode Map(ParsedEpisodeInfo parsedEpisodeInfo, int tvdbId, int tvRageId, string imdbId, int tmdbId, Series series, SearchCriteriaBase searchCriteria)
        {
            int? seasonNumber = parsedEpisodeInfo.SeasonNumbers.Any() ? parsedEpisodeInfo.SeasonNumbers.First() : null;
            var sceneMapping = _sceneMappingService.FindSceneMapping(parsedEpisodeInfo.SeriesTitle, parsedEpisodeInfo.ReleaseTitle, seasonNumber ?? -1);

            var remoteEpisode = new RemoteEpisode
            {
                ParsedEpisodeInfo = parsedEpisodeInfo,
                SceneMapping = sceneMapping,
                MappedSeasonNumber = seasonNumber
            };

            // For now we just detect tvdb vs scene, but we can do multiple 'origins' in the future.
            var sceneSource = true;
            if (sceneMapping != null)
            {
                remoteEpisode.MappedSeasonNumber = MapSeasonNumber(sceneMapping, seasonNumber, parsedEpisodeInfo.IsSeasonTitle);

                if (sceneMapping.SceneOrigin == "tvdb")
                {
                    sceneSource = false;
                }
            }

            if (series == null)
            {
                var seriesMatch = FindSeries(parsedEpisodeInfo, tvdbId, tvRageId, imdbId, tmdbId, sceneMapping, searchCriteria);

                if (seriesMatch != null)
                {
                    series = seriesMatch.Series;
                    remoteEpisode.SeriesMatchType = seriesMatch.MatchType;
                    remoteEpisode.AmbiguousSeries = seriesMatch.AmbiguousSeries;
                }
            }

            if (series != null)
            {
                remoteEpisode.Series = series;

                // Non-official order doesn't support remapped season numbers, clearing it out
                if (series.SeasonType != SeasonType.Official)
                {
                    if (seasonNumber.HasValue)
                    {
                        remoteEpisode.MappedSeasonNumber = seasonNumber;
                    }

                    remoteEpisode.SceneMapping = null;

                    sceneSource = false;
                }

                if (remoteEpisode.MappedSeasonNumber.HasValue &&
                    ValidateParsedEpisodeInfo.ValidateForSeriesType(parsedEpisodeInfo, series))
                {
                    remoteEpisode.Episodes = GetEpisodes(parsedEpisodeInfo, series, remoteEpisode.MappedSeasonNumber.Value, sceneSource, searchCriteria);
                }
            }

            remoteEpisode.Languages = parsedEpisodeInfo.Languages;

            if (remoteEpisode.Episodes == null)
            {
                remoteEpisode.Episodes = new List<Episode>();
            }

            if (searchCriteria != null)
            {
                var requestedEpisodes = searchCriteria.Episodes.ToDictionaryIgnoreDuplicates(v => v.Id);
                remoteEpisode.EpisodeRequested = remoteEpisode.Episodes.Any(v => requestedEpisodes.ContainsKey(v.Id));
            }

            return remoteEpisode;
        }

        public List<Episode> GetEpisodes(ParsedEpisodeInfo parsedEpisodeInfo, Series series, bool sceneSource, SearchCriteriaBase searchCriteria = null)
        {
            if (sceneSource)
            {
                var remoteEpisode = Map(parsedEpisodeInfo, 0, 0, null, 0, series, searchCriteria);

                return remoteEpisode.Episodes;
            }

            if (parsedEpisodeInfo.SeasonNumbers.Empty())
            {
                return new List<Episode>();
            }

            return GetEpisodes(parsedEpisodeInfo, series, parsedEpisodeInfo.SeasonNumbers.First(), sceneSource, searchCriteria);
        }

        private List<Episode> GetEpisodes(ParsedEpisodeInfo parsedEpisodeInfo, Series series, int mappedSeasonNumber, bool sceneSource, SearchCriteriaBase searchCriteria)
        {
            if (parsedEpisodeInfo.FullSeason)
            {
                if (parsedEpisodeInfo.IsMultiSeason)
                {
                    return GetMultiSeasonEpisodes(parsedEpisodeInfo, series, sceneSource);
                }

                return GetSeasonEpisodes(series, mappedSeasonNumber, sceneSource);
            }

            if (parsedEpisodeInfo.IsDaily)
            {
                var episodeInfo = GetDailyEpisode(series, parsedEpisodeInfo.AirDate, parsedEpisodeInfo.DailyPart, searchCriteria);

                if (episodeInfo != null)
                {
                    return new List<Episode> { episodeInfo };
                }

                return new List<Episode>();
            }

            if (parsedEpisodeInfo.IsAbsoluteNumbering)
            {
                return GetAnimeEpisodes(series, parsedEpisodeInfo, mappedSeasonNumber, sceneSource, searchCriteria);
            }

            if (parsedEpisodeInfo.IsPossibleSceneSeasonSpecial)
            {
                var parsedSpecialEpisodeInfo = ParseSpecialEpisodeTitle(parsedEpisodeInfo, parsedEpisodeInfo.ReleaseTitle, series);

                if (parsedSpecialEpisodeInfo != null)
                {
                    // Use the season number and disable scene source since the season/episode numbers that were returned are not scene numbers
                    return GetStandardEpisodes(series, parsedSpecialEpisodeInfo, parsedSpecialEpisodeInfo.SeasonNumbers.First(), false, searchCriteria);
                }
            }

            if (parsedEpisodeInfo.Special && mappedSeasonNumber != 0)
            {
                return new List<Episode>();
            }

            return GetStandardEpisodes(series, parsedEpisodeInfo, mappedSeasonNumber, sceneSource, searchCriteria);
        }

        public ParsedEpisodeInfo ParseSpecialEpisodeTitle(ParsedEpisodeInfo parsedEpisodeInfo, string releaseTitle, int tvdbId, int tvRageId, string imdbId, int tmdbId, SearchCriteriaBase searchCriteria = null)
        {
            if (searchCriteria != null)
            {
                if (tvdbId != 0 && tvdbId == searchCriteria.Series.TvdbId)
                {
                    return ParseSpecialEpisodeTitle(parsedEpisodeInfo, releaseTitle, searchCriteria.Series);
                }

                if (tvRageId != 0 && tvRageId == searchCriteria.Series.TvRageId)
                {
                    return ParseSpecialEpisodeTitle(parsedEpisodeInfo, releaseTitle, searchCriteria.Series);
                }

                if (imdbId.IsNotNullOrWhiteSpace() && imdbId.Equals(searchCriteria.Series.ImdbId, StringComparison.Ordinal))
                {
                    return ParseSpecialEpisodeTitle(parsedEpisodeInfo, releaseTitle, searchCriteria.Series);
                }

                if (tmdbId > 0 && tmdbId == searchCriteria.Series.TmdbId)
                {
                    return ParseSpecialEpisodeTitle(parsedEpisodeInfo, releaseTitle, searchCriteria.Series);
                }
            }

            var series = GetSeries(releaseTitle);

            if (series == null)
            {
                series = _seriesService.FindByTitleInexact(releaseTitle);
            }

            if (series == null && tvdbId > 0)
            {
                series = _seriesService.FindByTvdbId(tvdbId);
            }

            if (series == null && tvRageId > 0)
            {
                series = FindSeriesByTvRageId(tvRageId, parsedEpisodeInfo?.SeriesTitle);
            }

            if (series == null && imdbId.IsNotNullOrWhiteSpace())
            {
                series = FindSeriesByImdbId(imdbId, parsedEpisodeInfo?.SeriesTitle);
            }

            if (series == null && tmdbId > 0)
            {
                series = FindSeriesByTmdbId(tmdbId, parsedEpisodeInfo?.SeriesTitle);
            }

            if (series == null)
            {
                _logger.Debug("No matching series {0}", releaseTitle);
                return null;
            }

            return ParseSpecialEpisodeTitle(parsedEpisodeInfo, releaseTitle, series);
        }

        private List<Episode> GetSeasonEpisodes(Series series, int mappedSeasonNumber, bool sceneSource)
        {
            if (series.UseSceneNumbering && sceneSource)
            {
                var episodes = _episodeService.GetEpisodesBySceneSeason(series.Id, mappedSeasonNumber);

                // If episodes were found by the scene season number return them, otherwise fallback to look-up by season number
                if (episodes.Any())
                {
                    return episodes;
                }
            }

            return _episodeService.GetEpisodesBySeason(series.Id, mappedSeasonNumber);
        }

        private List<Episode> GetMultiSeasonEpisodes(ParsedEpisodeInfo parsedEpisodeInfo, Series series, bool sceneSource)
        {
            var sceneMappings = sceneSource
                ? _sceneMappingService.FindSceneMappings(parsedEpisodeInfo.SeriesTitle, parsedEpisodeInfo.ReleaseTitle, series.TvdbId, parsedEpisodeInfo.SeasonNumbers)
                : new Dictionary<int, SceneMapping>();

            var seriesEpisodes = _episodeService.GetEpisodeBySeries(series.Id);
            var episodes = new List<Episode>();

            foreach (var seasonNumber in parsedEpisodeInfo.SeasonNumbers)
            {
                var mappedSeasonNumber = seasonNumber;
                var seasonSceneSource = sceneSource;

                if (sceneMappings.TryGetValue(seasonNumber, out var sceneMapping))
                {
                    mappedSeasonNumber = MapSeasonNumber(sceneMapping, seasonNumber, false).Value;
                    seasonSceneSource = sceneMapping.SceneOrigin != "tvdb";
                }

                var seasonEpisodes = series.UseSceneNumbering && seasonSceneSource
                    ? seriesEpisodes.Where(e => e.SceneSeasonNumber == mappedSeasonNumber).ToList()
                    : [];

                if (seasonEpisodes.Empty())
                {
                    seasonEpisodes = seriesEpisodes.Where(e => e.SeasonNumber == mappedSeasonNumber).ToList();
                }

                episodes.AddRange(seasonEpisodes);
            }

            return episodes.DistinctBy(e => e.Id).ToList();
        }

        private static int? MapSeasonNumber(SceneMapping sceneMapping, int? seasonNumber, bool isSeasonTitle)
        {
            var mappedSeasonNumber = seasonNumber;

            if (sceneMapping.SeasonNumber.HasValue && sceneMapping.SeasonNumber.Value >= 0 &&
                sceneMapping.SceneSeasonNumber <= seasonNumber)
            {
                mappedSeasonNumber += sceneMapping.SeasonNumber.Value - sceneMapping.SceneSeasonNumber.Value;
            }

            if (isSeasonTitle)
            {
                var seasonTitleSeasonNumber = sceneMapping.SceneSeasonNumber.NonNegative() ?? sceneMapping.SeasonNumber.NonNegative();

                if (seasonTitleSeasonNumber.HasValue)
                {
                    // Assign the season number from the mapping so we have a valid season number
                    mappedSeasonNumber = seasonTitleSeasonNumber.Value;
                }
            }

            if (sceneMapping.SceneOrigin != "tvdb" &&
                sceneMapping.Type == "XemService" &&
                sceneMapping.SceneSeasonNumber.NonNegative().HasValue &&
                seasonNumber == 1 &&
                sceneMapping.SceneSeasonNumber != seasonNumber)
            {
                mappedSeasonNumber = sceneMapping.SceneSeasonNumber.Value;
            }

            return mappedSeasonNumber;
        }

        public ParsedEpisodeInfo ParseSpecialEpisodeTitle(ParsedEpisodeInfo parsedEpisodeInfo, string releaseTitle, Series series)
        {
            // SxxE00 episodes are sometimes mapped via TheXEM, don't use episode title parsing in that case.
            if (parsedEpisodeInfo != null && parsedEpisodeInfo.IsPossibleSceneSeasonSpecial && series.UseSceneNumbering)
            {
                if (_episodeService.FindEpisodesBySceneNumbering(series.Id, parsedEpisodeInfo.SeasonNumbers.First(), 0).Any())
                {
                    return parsedEpisodeInfo;
                }
            }

            // find special episode in series season 0
            var episode = _episodeService.FindEpisodeByTitle(series.Id, 0, releaseTitle);

            if (episode != null)
            {
                // create parsed info from tv episode
                var info = new ParsedEpisodeInfo
                {
                    ReleaseTitle = releaseTitle,
                    SeriesTitle = series.Title,
                    SeriesTitleInfo = new SeriesTitleInfo
                        {
                            Title = series.Title
                        },
                    SeasonNumbers = [episode.SeasonNumber],
                    EpisodeNumbers = new int[1] { episode.EpisodeNumber },
                    FullSeason = false,
                    Quality = QualityParser.ParseQuality(releaseTitle),
                    ReleaseGroup = ReleaseGroupParser.ParseReleaseGroup(releaseTitle),
                    Languages = LanguageParser.ParseLanguages(releaseTitle),
                    Special = true
                };

                _logger.Debug("Found special episode {0} for title '{1}'", info, releaseTitle);
                return info;
            }

            return null;
        }

        private FindSeriesResult FindSeries(ParsedEpisodeInfo parsedEpisodeInfo, int tvdbId, int tvRageId, string imdbId, int tmdbId, SceneMapping sceneMapping, SearchCriteriaBase searchCriteria)
        {
            Series series = null;

            if (sceneMapping != null)
            {
                if (searchCriteria != null && searchCriteria.Series.TvdbId == sceneMapping.TvdbId)
                {
                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Alias);
                }

                series = _seriesService.FindByTvdbId(sceneMapping.TvdbId);

                if (series == null)
                {
                    _logger.Debug("No matching series {0}", parsedEpisodeInfo.SeriesTitle);
                    return null;
                }

                return new FindSeriesResult(series, SeriesMatchType.Alias);
            }

            if (searchCriteria != null)
            {
                if (searchCriteria.Series.CleanOriginalTitle.IsNotNullOrWhiteSpace() &&
                    searchCriteria.Series.CleanOriginalTitle == parsedEpisodeInfo.SeriesTitle.CleanSeriesTitle())
                {
                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Title);
                }

                if (searchCriteria.Series.CleanTitle == parsedEpisodeInfo.SeriesTitle.CleanSeriesTitle())
                {
                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Title);
                }

                if (MatchesOnlyByEnglishTitle(searchCriteria.Series, parsedEpisodeInfo.SeriesTitle))
                {
                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Title);
                }

                if (tvdbId > 0 && tvdbId == searchCriteria.Series.TvdbId)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TVDB ID {0}, an alias may be needed for: {1}", tvdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TvdbId", tvdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TvdbIdMatch", tvdbId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Id);
                }

                if (tvRageId > 0 && tvRageId == searchCriteria.Series.TvRageId && tvdbId <= 0)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TVRage ID {0}, an alias may be needed for: {1}", tvRageId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TvRageId", tvRageId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TvRageIdMatch", tvRageId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Id);
                }

                if (imdbId.IsNotNullOrWhiteSpace() && imdbId.Equals(searchCriteria.Series.ImdbId, StringComparison.Ordinal) && tvdbId <= 0)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by IMDb ID {0}, an alias may be needed for: {1}", imdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("ImdbId", imdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("ImdbIdMatch", imdbId, parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Id);
                }

                if (tmdbId > 0 && tmdbId == searchCriteria.Series.TmdbId && tvdbId <= 0)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TMDb ID {0}, an alias may be needed for: {1}", tmdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TmdbId", tmdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TmdbIdMatch", tmdbId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    return new FindSeriesResult(searchCriteria.Series, SeriesMatchType.Id);
                }
            }

            var ambiguousSeries = new List<Series>();
            var matchType = SeriesMatchType.Unknown;
            var englishMatches = new List<Series>();
            series = FindByTitle(parsedEpisodeInfo.SeriesTitle, ambiguousSeries, englishMatches);

            if (series != null)
            {
                matchType = SeriesMatchType.Title;
            }

            if (series == null && englishMatches.Empty() && parsedEpisodeInfo.SeriesTitleInfo.AllTitles != null)
            {
                series = GetSeriesByAllTitles(parsedEpisodeInfo, ambiguousSeries, englishMatches);
                matchType = SeriesMatchType.Title;
            }

            if (series == null && parsedEpisodeInfo.SeriesTitleInfo.Year > 0)
            {
                series = FindByTitle(parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear, parsedEpisodeInfo.SeriesTitleInfo.Year, ambiguousSeries, englishMatches);
                matchType = SeriesMatchType.Title;

                if (series == null)
                {
                    series = GetSeriesAliasTitleAndYear(parsedEpisodeInfo);
                    matchType = SeriesMatchType.Alias;
                }
            }

            if (series == null)
            {
                series = SelectEnglishMatch(englishMatches, ambiguousSeries);
                matchType = SeriesMatchType.Title;
            }

            if (series == null && tvdbId > 0)
            {
                series = _seriesService.FindByTvdbId(tvdbId);

                if (series != null)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TVDB ID {0}, an alias may be needed for: {1}", tvdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TvdbId", tvdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TvdbIdMatch", tvdbId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    matchType = SeriesMatchType.Id;
                }
            }

            if (series == null && tvRageId > 0 && tvdbId <= 0)
            {
                series = FindSeriesByTvRageId(tvRageId, parsedEpisodeInfo?.SeriesTitle, ambiguousSeries);

                if (series != null)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TVRage ID {0}, an alias may be needed for: {1}", tvRageId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TvRageId", tvRageId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TvRageIdMatch", tvRageId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    matchType = SeriesMatchType.Id;
                }
            }

            if (series == null && imdbId.IsNotNullOrWhiteSpace() && tvdbId <= 0)
            {
                series = FindSeriesByImdbId(imdbId, parsedEpisodeInfo?.SeriesTitle, ambiguousSeries);

                if (series != null)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by IMDb ID {0}, an alias may be needed for: {1}", imdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("ImdbId", imdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("ImdbIdMatch", imdbId, parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    matchType = SeriesMatchType.Id;
                }
            }

            if (series == null && tmdbId > 0 && tvdbId <= 0)
            {
                series = FindSeriesByTmdbId(tmdbId, parsedEpisodeInfo?.SeriesTitle, ambiguousSeries);

                if (series != null)
                {
                    _logger.ForDebugEvent()
                           .Message("Found matching series by TMDb ID {0}, an alias may be needed for: {1}", tmdbId, parsedEpisodeInfo.SeriesTitle)
                           .Property("TmdbId", tmdbId)
                           .Property("ParsedEpisodeInfo", parsedEpisodeInfo)
                           .WriteSentryWarn("TmdbIdMatch", tmdbId.ToString(), parsedEpisodeInfo.SeriesTitle)
                           .Log();

                    matchType = SeriesMatchType.Id;
                }
            }

            if (series == null && ambiguousSeries.Any())
            {
                _logger.Debug("Unable to select a series for {0}, matches multiple series: {1}", parsedEpisodeInfo.SeriesTitle, string.Join(", ", ambiguousSeries));
                return new FindSeriesResult(null, SeriesMatchType.Unknown) { AmbiguousSeries = ambiguousSeries };
            }

            if (series == null)
            {
                _logger.Debug("No matching series {0}", parsedEpisodeInfo.SeriesTitle);
                return null;
            }

            return new FindSeriesResult(series, matchType);
        }

        private Series FindSeriesByTvRageId(int tvRageId, string seriesTitle, List<Series> ambiguousSeries = null)
        {
            return SelectSeries(_seriesService.FindByTvRageId(tvRageId), seriesTitle, ambiguousSeries);
        }

        private Series FindSeriesByImdbId(string imdbId, string seriesTitle, List<Series> ambiguousSeries = null)
        {
            return SelectSeries(_seriesService.FindByImdbId(imdbId), seriesTitle, ambiguousSeries);
        }

        private Series FindSeriesByTmdbId(int tmdbId, string seriesTitle, List<Series> ambiguousSeries = null)
        {
            return SelectSeries(_seriesService.FindByTmdbId(tmdbId), seriesTitle, ambiguousSeries);
        }

        private Series SelectSeries(List<Series> matches, string seriesTitle, List<Series> ambiguousSeries)
        {
            if (matches.Count <= 1)
            {
                return matches.FirstOrDefault();
            }

            var cleanTitle = seriesTitle?.CleanSeriesTitle();

            if (cleanTitle.IsNotNullOrWhiteSpace())
            {
                var titleMatches = matches.Where(s => s.CleanTitle == cleanTitle).ToList();

                if (titleMatches.Empty())
                {
                    titleMatches = matches.Where(s => s.CleanOriginalTitle == cleanTitle).ToList();
                }

                if (titleMatches.Empty())
                {
                    var englishMatchIds = _seriesService.FindAllByEnglishTitle(seriesTitle).Select(s => s.Id).ToHashSet();
                    titleMatches = matches.Where(s => englishMatchIds.Contains(s.Id)).ToList();
                }

                if (titleMatches.Count == 1)
                {
                    return titleMatches.First();
                }
            }

            _logger.Debug("ID matches multiple series ({0}), unable to select one for '{1}'", string.Join(", ", matches), seriesTitle);

            AddAmbiguousSeries(matches, ambiguousSeries);

            return null;
        }

        // English title matches are set aside instead of returned, so they can't take precedence over
        // a title, original title or scene mapping that is found by a later lookup.
        private Series FindByTitle(string title, List<Series> ambiguousSeries, List<Series> englishMatches)
        {
            var titleMatches = _seriesService.FindAllByTitle(title);

            if (titleMatches.Empty())
            {
                englishMatches.AddRange(_seriesService.FindAllByEnglishTitle(title));
            }

            return SelectTitleMatch(titleMatches, ambiguousSeries);
        }

        private Series FindByTitle(string title, int year, List<Series> ambiguousSeries, List<Series> englishMatches)
        {
            var titleMatches = _seriesService.FindAllByTitle(title, year);

            if (titleMatches.Empty())
            {
                englishMatches.AddRange(_seriesService.FindAllByEnglishTitle(title, year));
            }

            return SelectTitleMatch(titleMatches, ambiguousSeries);
        }

        private static Series SelectEnglishMatch(List<Series> englishMatches, List<Series> ambiguousSeries)
        {
            // Several series already match by title, which wins over an English title match
            if (ambiguousSeries.Any())
            {
                return null;
            }

            return SelectTitleMatch(englishMatches.DistinctBy(s => s.Id).ToList(), ambiguousSeries);
        }

        private bool MatchesOnlyByEnglishTitle(Series series, string title)
        {
            var englishMatches = _seriesService.FindAllByEnglishTitle(title);

            return englishMatches.Count == 1 &&
                   englishMatches.First().Id == series.Id &&
                   _seriesService.FindAllByTitle(title).Empty();
        }

        private static Series SelectTitleMatch(List<Series> titleMatches, List<Series> ambiguousSeries)
        {
            if (titleMatches.Count == 1)
            {
                return titleMatches.First();
            }

            AddAmbiguousSeries(titleMatches, ambiguousSeries);

            return null;
        }

        private static void AddAmbiguousSeries(List<Series> matches, List<Series> ambiguousSeries)
        {
            ambiguousSeries?.AddRange(matches.Where(s => ambiguousSeries.All(a => a.Id != s.Id)));
        }

        private Episode GetDailyEpisode(Series series, string airDate, int? part, SearchCriteriaBase searchCriteria)
        {
            Episode episodeInfo = null;

            if (searchCriteria != null)
            {
                episodeInfo = searchCriteria.Episodes.SingleOrDefault(
                    e => e.AirDate == airDate);
            }

            if (episodeInfo == null)
            {
                episodeInfo = _episodeService.FindEpisode(series.Id, airDate, part);
            }

            return episodeInfo;
        }

        private List<Episode> GetAnimeEpisodes(Series series, ParsedEpisodeInfo parsedEpisodeInfo, int seasonNumber, bool sceneSource, SearchCriteriaBase searchCriteria)
        {
            var result = new List<Episode>();

            var sceneSeasonNumber = _sceneMappingService.GetSceneSeasonNumber(parsedEpisodeInfo.SeriesTitle, parsedEpisodeInfo.ReleaseTitle);

            foreach (var absoluteEpisodeNumber in parsedEpisodeInfo.AbsoluteEpisodeNumbers)
            {
                var episodes = new List<Episode>();

                if (parsedEpisodeInfo.Special)
                {
                    var episode = _episodeService.FindEpisode(series.Id, 0, absoluteEpisodeNumber);
                    episodes.AddIfNotNull(episode);
                }
                else if (sceneSource)
                {
                    // Is there a reason why we excluded season 1 from this handling before?
                    // Might have something to do with the scene name to season number check
                    // If this needs to be reverted tests will need to be added
                    if (sceneSeasonNumber.HasValue)
                    {
                        episodes = _episodeService.FindEpisodesBySceneNumbering(series.Id, sceneSeasonNumber.Value, absoluteEpisodeNumber);

                        if (episodes.Empty())
                        {
                            var episode = _episodeService.FindEpisode(series.Id, sceneSeasonNumber.Value, absoluteEpisodeNumber);
                            episodes.AddIfNotNull(episode);
                        }
                    }
                    else if (parsedEpisodeInfo.SeasonNumbers.FirstOrDefault() > 1 && parsedEpisodeInfo.EpisodeNumbers.Empty())
                    {
                        episodes = _episodeService.FindEpisodesBySceneNumbering(series.Id, parsedEpisodeInfo.SeasonNumbers.First(), absoluteEpisodeNumber);

                        if (episodes.Empty())
                        {
                            var episode = _episodeService.FindEpisode(series.Id, parsedEpisodeInfo.SeasonNumbers.First(), absoluteEpisodeNumber);
                            episodes.AddIfNotNull(episode);
                        }
                    }
                    else
                    {
                        episodes = _episodeService.FindEpisodesBySceneNumbering(series.Id, absoluteEpisodeNumber);

                        // Don't allow multiple results without a scene name mapping.
                        if (episodes.Count > 1)
                        {
                            episodes.Clear();
                        }
                    }
                }

                if (episodes.Empty())
                {
                    var episode = _episodeService.FindEpisode(series.Id, absoluteEpisodeNumber);
                    episodes.AddIfNotNull(episode);
                }

                foreach (var episode in episodes)
                {
                    _logger.Debug("Using absolute episode number {0} for: {1} - TVDB: {2}x{3:00}",
                                absoluteEpisodeNumber,
                                series.Title,
                                episode.SeasonNumber,
                                episode.EpisodeNumber);

                    result.Add(episode);
                }
            }

            return result;
        }

        private List<Episode> GetStandardEpisodes(Series series, ParsedEpisodeInfo parsedEpisodeInfo, int mappedSeasonNumber, bool sceneSource, SearchCriteriaBase searchCriteria)
        {
            var result = new List<Episode>();

            if (parsedEpisodeInfo.EpisodeNumbers == null)
            {
                return new List<Episode>();
            }

            foreach (var episodeNumber in parsedEpisodeInfo.EpisodeNumbers)
            {
                if (series.UseSceneNumbering && sceneSource)
                {
                    var episodes = new List<Episode>();

                    if (searchCriteria != null)
                    {
                        episodes = searchCriteria.Episodes.Where(e => e.SceneSeasonNumber == parsedEpisodeInfo.SeasonNumbers.FirstOrDefault(-1) &&
                                                                      e.SceneEpisodeNumber == episodeNumber).ToList();
                    }

                    if (!episodes.Any())
                    {
                        episodes = _episodeService.FindEpisodesBySceneNumbering(series.Id, mappedSeasonNumber, episodeNumber);
                    }

                    if (episodes != null && episodes.Any())
                    {
                        _logger.Debug("Using Scene to TVDB Mapping for: {0} - Scene: {1}x{2:00} - TVDB: {3}",
                                    series.Title,
                                    episodes.First().SceneSeasonNumber,
                                    episodes.First().SceneEpisodeNumber,
                                    string.Join(", ", episodes.Select(e => string.Format("{0}x{1:00}", e.SeasonNumber, e.EpisodeNumber))));

                        result.AddRange(episodes);
                        continue;
                    }
                }

                Episode episodeInfo = null;

                if (searchCriteria != null)
                {
                    episodeInfo = searchCriteria.Episodes.SingleOrDefault(e => e.SeasonNumber == mappedSeasonNumber && e.EpisodeNumber == episodeNumber);
                }

                if (episodeInfo == null)
                {
                    episodeInfo = _episodeService.FindEpisode(series.Id, mappedSeasonNumber, episodeNumber);
                }

                if (episodeInfo != null)
                {
                    result.Add(episodeInfo);
                }
                else
                {
                    _logger.Debug("Unable to find {0}", parsedEpisodeInfo);
                }
            }

            return result;
        }
    }
}
