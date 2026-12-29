using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Notifications.PunchPlay.Resource;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public class PunchPlay : NotificationBase<PunchPlaySettings>
    {
        // PunchPlay only lists what is in a collection; Sonarr files are always digital copies
        private const string DigitalFormat = "digital";
        private const string ShowKind = "show";
        private const string OwnedStatus = "owned";
        private const string WantedStatus = "wanted";

        // PunchPlay rotates the refresh token on every use and revokes the connection if an old one is reused,
        // so refreshes must never run at the same time.
        private static readonly object RefreshLock = new();

        private readonly IPunchPlayProxy _proxy;
        private readonly INotificationRepository _notificationRepository;
        private readonly IMediaFileService _mediaFileService;
        private readonly ILocalizationService _localizationService;
        private readonly Logger _logger;

        public PunchPlay(IPunchPlayProxy proxy, INotificationRepository notificationRepository, IMediaFileService mediaFileService, ILocalizationService localizationService, Logger logger)
        {
            _proxy = proxy;
            _notificationRepository = notificationRepository;
            _mediaFileService = mediaFileService;
            _localizationService = localizationService;
            _logger = logger;
        }

        public override string Link => "https://punchplay.tv/";
        public override string Name => "PunchPlay";

        public override void OnDownload(DownloadMessage message)
        {
            RefreshTokenIfNecessary();
            AddSeasonToCollection(message.Series, message.EpisodeFile);
        }

        public override void OnImportComplete(ImportCompleteMessage message)
        {
            RefreshTokenIfNecessary();

            // PunchPlay collects by season, so only send one item per season
            foreach (var episodeFile in message.EpisodeFiles.GroupBy(f => f.SeasonNumber).Select(g => g.First()))
            {
                AddSeasonToCollection(message.Series, episodeFile);
            }
        }

        public override void OnEpisodeFileDelete(EpisodeDeleteMessage deleteMessage)
        {
            // An upgrade is followed by an import of the new file, which updates the season's details
            if (deleteMessage.Reason == DeleteMediaFileReason.Upgrade)
            {
                return;
            }

            var series = deleteMessage.Series;
            var seasonNumber = deleteMessage.EpisodeFile.SeasonNumber;

            if (_mediaFileService.GetFilesBySeason(series.Id, seasonNumber).Any())
            {
                return;
            }

            RefreshTokenIfNecessary();
            RemoveFromCollection(series, i => i.Season == seasonNumber);
        }

        public override void OnSeriesAdd(SeriesAddMessage message)
        {
            RefreshTokenIfNecessary();
            AddSeriesToCollection(message.Series);
        }

        public override void OnSeriesDelete(SeriesDeleteMessage deleteMessage)
        {
            RefreshTokenIfNecessary();
            RemoveFromCollection(deleteMessage.Series, _ => true);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            RefreshTokenIfNecessary();

            try
            {
                _proxy.GetUserName(Settings.AccessToken);
            }
            catch (HttpException ex)
            {
                if (ex.Response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _logger.Error(ex, "Access Token is invalid: " + ex.Message);

                    failures.Add(new ValidationFailure("Token", _localizationService.GetLocalizedString("NotificationsValidationInvalidAccessToken")));
                }
                else
                {
                    _logger.Error(ex, "Unable to send test message: " + ex.Message);

                    failures.Add(new ValidationFailure("Token", _localizationService.GetLocalizedString("NotificationsValidationUnableToSendTestMessage", new Dictionary<string, object> { { "exceptionMessage", ex.Message } })));
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to send test message: " + ex.Message);

                failures.Add(new ValidationFailure("", _localizationService.GetLocalizedString("NotificationsValidationUnableToSendTestMessage", new Dictionary<string, object> { { "exceptionMessage", ex.Message } })));
            }

            return new ValidationResult(failures);
        }

        public override object RequestAction(string action, IDictionary<string, string> query)
        {
            if (action == "startOAuth")
            {
                var request = _proxy.GetOAuthRequest(query["callbackUrl"]);

                return new
                {
                    OauthUrl = request.Url.ToString()
                };
            }
            else if (action == "getOAuthToken")
            {
                return new
                {
                    accessToken = query["access_token"],
                    expires = DateTime.UtcNow.AddSeconds(int.Parse(query["expires_in"])),
                    refreshToken = query["refresh_token"],
                    authUser = _proxy.GetUserName(query["access_token"])
                };
            }

            return new { };
        }

        private void RefreshTokenIfNecessary()
        {
            if (Settings.Expires < DateTime.UtcNow.AddMinutes(5))
            {
                lock (RefreshLock)
                {
                    // Another notification run may have refreshed (and rotated) the token while we waited
                    ReloadTokens();

                    if (Settings.Expires < DateTime.UtcNow.AddMinutes(5))
                    {
                        RefreshToken();
                    }
                }
            }
        }

        private void ReloadTokens()
        {
            if (Definition.Id <= 0)
            {
                return;
            }

            if (_notificationRepository.Get(Definition.Id)?.Settings is PunchPlaySettings stored && stored.Expires > Settings.Expires)
            {
                Settings.AccessToken = stored.AccessToken;
                Settings.RefreshToken = stored.RefreshToken;
                Settings.Expires = stored.Expires;
            }
        }

        private void RefreshToken()
        {
            _logger.Trace("Refreshing Token");

            Settings.Validate().Filter("RefreshToken").ThrowOnError();

            try
            {
                var token = _proxy.RefreshAuthToken(Settings.RefreshToken);

                if (token != null)
                {
                    Settings.AccessToken = token.AccessToken;
                    Settings.Expires = DateTime.UtcNow.AddSeconds(token.ExpiresIn);
                    Settings.RefreshToken = token.RefreshToken ?? Settings.RefreshToken;

                    // Save straight away, the previous refresh token can't be used again
                    if (Definition.Id > 0)
                    {
                        _notificationRepository.UpdateSettings((NotificationDefinition)Definition);
                    }
                }
            }
            catch (HttpException ex)
            {
                _logger.Warn(ex, "Error refreshing PunchPlay access token");
            }
        }

        private void AddSeasonToCollection(Series series, EpisodeFile episodeFile)
        {
            var tmdbId = GetTmdbId(series);

            if (!tmdbId.HasValue)
            {
                return;
            }

            var resolution = MapResolution(episodeFile.Quality.Quality.Resolution, episodeFile.MediaInfo?.ScanType);
            var hdr = MapHdr(episodeFile);
            var audio = MapAudio(episodeFile);
            var audioChannels = MapAudioChannels(episodeFile);
            var digitalSource = MapDigitalSource();

            var payload = new PunchPlayCollectionItemResource
            {
                Kind = ShowKind,
                SourceId = tmdbId.Value,
                Title = series.Title,
                Year = series.Year > 0 ? series.Year : null,
                Format = DigitalFormat,
                Season = episodeFile.SeasonNumber,
                IsAnime = series.SeriesType == SeriesTypes.Anime,
                Status = OwnedStatus,
                Resolution = resolution,
                Hdr = hdr,
                Audio = audio,
                AudioChannels = audioChannels,
                DigitalSource = digitalSource
            };

            var result = _proxy.AddToCollection(payload, Settings.AccessToken);

            // Adding an item that already exists returns it unchanged, so update it with the new file's details.
            // Unknown details are left out so they don't clear what is already on PunchPlay.
            if (!result.Created)
            {
                var update = new PunchPlayCollectionItemUpdateResource
                {
                    Status = OwnedStatus,
                    Resolution = resolution,
                    Hdr = hdr,
                    Audio = audio,
                    AudioChannels = audioChannels,
                    DigitalSource = digitalSource
                };

                _proxy.UpdateCollectionItem(result.Id, update, Settings.AccessToken);
            }
        }

        private void AddSeriesToCollection(Series series)
        {
            var tmdbId = GetTmdbId(series);

            if (!tmdbId.HasValue)
            {
                return;
            }

            var payload = new PunchPlayCollectionItemResource
            {
                Kind = ShowKind,
                SourceId = tmdbId.Value,
                Title = series.Title,
                Year = series.Year > 0 ? series.Year : null,
                Format = DigitalFormat,
                IsAnime = series.SeriesType == SeriesTypes.Anime,
                Status = WantedStatus,
                DigitalSource = MapDigitalSource()
            };

            _proxy.AddToCollection(payload, Settings.AccessToken);
        }

        private void RemoveFromCollection(Series series, Func<PunchPlayCollectionListItemResource, bool> predicate)
        {
            var tmdbId = GetTmdbId(series);

            if (!tmdbId.HasValue)
            {
                return;
            }

            var items = _proxy.GetShowCollection(Settings.AccessToken)
                .Where(i => i.TmdbId == tmdbId.Value && i.Format == DigitalFormat)
                .Where(predicate)
                .ToList();

            foreach (var item in items)
            {
                _proxy.RemoveFromCollection(item.Id, Settings.AccessToken);
            }
        }

        private int? GetTmdbId(Series series)
        {
            if (series.TmdbId > 0)
            {
                return series.TmdbId;
            }

            // PunchPlay only accepts TMDB ids when adding, sending the TVDB id would add a different title
            var tmdbId = _proxy.GetTmdbIdForTvdbId(series.TvdbId, Settings.AccessToken);

            if (!tmdbId.HasValue)
            {
                _logger.Warn("Unable to find TMDB id for {0}, it will not be sent to PunchPlay", series.Title);
            }

            return tmdbId;
        }

        private string MapDigitalSource()
        {
            return ((PunchPlayDigitalSource)Settings.DigitalSource) switch
            {
                PunchPlayDigitalSource.Plex => "plex",
                PunchPlayDigitalSource.Jellyfin => "jellyfin",
                PunchPlayDigitalSource.Emby => "emby",
                _ => "other"
            };
        }

        private string MapResolution(int resolution, string scanType)
        {
            var scanIdentifier = scanType.IsNotNullOrWhiteSpace() && PunchPlayInterlacedTypes.InterlacedTypes.Contains(scanType) ? "i" : "p";

            return resolution switch
            {
                2160 => "2160p",
                1080 => $"1080{scanIdentifier}",
                720 => "720p",
                576 => $"576{scanIdentifier}",
                480 => $"480{scanIdentifier}",
                _ => null
            };
        }

        private List<string> MapHdr(EpisodeFile episodeFile)
        {
            var hdr = episodeFile.MediaInfo?.VideoHdrFormat switch
            {
                HdrFormat.DolbyVision or HdrFormat.DolbyVisionSdr => new List<string> { "dolby_vision" },
                HdrFormat.DolbyVisionHdr10 => new List<string> { "dolby_vision", "hdr10" },
                HdrFormat.DolbyVisionHdr10Plus => new List<string> { "dolby_vision", "hdr10_plus" },
                HdrFormat.DolbyVisionHlg => new List<string> { "dolby_vision", "hlg" },
                HdrFormat.Hdr10 => new List<string> { "hdr10" },
                HdrFormat.Hdr10Plus => new List<string> { "hdr10_plus" },
                HdrFormat.Hlg10 => new List<string> { "hlg" },
                _ => null
            };

            return hdr;
        }

        private string MapAudio(EpisodeFile episodeFile)
        {
            if (episodeFile.MediaInfo is not { PrimaryAudioStream: not null })
            {
                return null;
            }

            var audioCodec = MediaInfoFormatter.FormatAudioCodec(episodeFile.MediaInfo.PrimaryAudioStream, episodeFile.SceneName);

            return audioCodec switch
            {
                "AC3" => "dolby_digital",
                "EAC3" => "dolby_digital_plus",
                "TrueHD" => "dolby_truehd",
                "EAC3 Atmos" => "dolby_digital_plus_atmos",
                "TrueHD Atmos" => "dolby_atmos",
                "DTS" => "dts",
                "DTS-ES" => "dts",
                "DTS-HD MA" => "dts_ma",
                "DTS-HD HRA" => "dts_hr",
                "DTS-X" => "dts_x",
                "MP3" => "mp3",
                "MP2" => "mp2",
                "Vorbis" => "ogg",
                "WMA" => "wma",
                "AAC" => "aac",
                "PCM" => "lpcm",
                "FLAC" => "flac",
                "Opus" => "ogg_opus",
                _ => null
            };
        }

        private string MapAudioChannels(EpisodeFile episodeFile)
        {
            if (episodeFile.MediaInfo is not { PrimaryAudioStream: not null })
            {
                return null;
            }

            var audioChannels = MediaInfoFormatter.FormatAudioChannels(episodeFile.MediaInfo.PrimaryAudioStream);

            return audioChannels == 0 ? null : audioChannels.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
