using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Notifications;
using NzbDrone.Core.Notifications.PunchPlay;
using NzbDrone.Core.Notifications.PunchPlay.Resource;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.NotificationTests.PunchPlayTests
{
    [TestFixture]
    public class PunchPlayFixture : CoreTest<PunchPlay>
    {
        private const int TmdbId = 1399;

        private Series _series;
        private DownloadMessage _downloadMessage;
        private NotificationDefinition _definition;

        [SetUp]
        public void Setup()
        {
            _series = new Series
            {
                Id = 1,
                Title = "Test Series",
                Year = 2011,
                TvdbId = 121361,
                TmdbId = TmdbId,
                SeriesType = SeriesTypes.Standard
            };

            _downloadMessage = new DownloadMessage
            {
                Series = _series,
                EpisodeFile = new EpisodeFile
                {
                    SeasonNumber = 2,
                    MediaInfo = null,
                    Quality = new QualityModel
                    {
                        Quality = Quality.Unknown
                    },
                    Episodes = new List<Episode>
                    {
                        new Episode { EpisodeNumber = 1 }
                    }
                }
            };

            _definition = new NotificationDefinition
            {
                Id = 1,
                Settings = new PunchPlaySettings
                {
                    AccessToken = "access",
                    RefreshToken = "refresh",
                    Expires = DateTime.UtcNow.AddDays(1)
                }
            };

            Subject.Definition = _definition;

            GivenAddResult(true);
        }

        private void GivenAddResult(bool created)
        {
            Mocker.GetMock<IPunchPlayProxy>()
                  .Setup(s => s.AddToCollection(It.IsAny<PunchPlayCollectionItemResource>(), It.IsAny<string>()))
                  .Returns(new PunchPlayAddResult { Id = 42, Created = created });
        }

        private void GivenValidMediaInfo(Quality quality, string channelPositions, int channels, string audioFormat, string scanType, HdrFormat hdrFormat = HdrFormat.None)
        {
            _downloadMessage.EpisodeFile.MediaInfo = new MediaInfoModel
            {
                AudioStreams =
                [
                    new MediaInfoAudioStreamModel
                    {
                        ChannelPositions = channelPositions,
                        Channels = channels,
                        Format = audioFormat
                    }
                ],
                ScanType = scanType,
                VideoHdrFormat = hdrFormat
            };

            _downloadMessage.EpisodeFile.Quality.Quality = quality;
        }

        private void GivenCollection(params PunchPlayCollectionListItemResource[] items)
        {
            Mocker.GetMock<IPunchPlayProxy>()
                  .Setup(s => s.GetShowCollection(It.IsAny<string>()))
                  .Returns(items.ToList());
        }

        [Test]
        public void should_add_season_to_collection_with_null_details_if_mediainfo_is_null()
        {
            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r =>
                      r.Kind == "show" &&
                      r.SourceId == TmdbId &&
                      r.Season == 2 &&
                      r.Format == "digital" &&
                      r.Status == "owned" &&
                      r.Resolution == null &&
                      r.Hdr == null &&
                      r.Audio == null &&
                      r.AudioChannels == null),
                  "access"),
                  Times.Once());
        }

        [Test]
        public void should_add_season_to_collection_with_mediainfo_details()
        {
            GivenValidMediaInfo(Quality.WEBDL2160p, "5.1", 6, "dts", "Progressive", HdrFormat.DolbyVisionHdr10);

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r =>
                      r.Resolution == "2160p" &&
                      r.Hdr.SequenceEqual(new[] { "dolby_vision", "hdr10" }) &&
                      r.Audio == "dts" &&
                      r.AudioChannels == "5.1" &&
                      r.DigitalSource == "plex"),
                  It.IsAny<string>()),
                  Times.Once());
        }

        [Test]
        public void should_map_interlaced_resolution()
        {
            GivenValidMediaInfo(Quality.HDTV1080p, null, 2, "aac", "Interlaced");

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r => r.Resolution == "1080i"), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_set_is_anime_for_anime_series()
        {
            _series.SeriesType = SeriesTypes.Anime;

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r => r.IsAnime), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_not_update_item_if_it_was_created()
        {
            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.UpdateCollectionItem(It.IsAny<int>(), It.IsAny<PunchPlayCollectionItemUpdateResource>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_update_existing_item_with_new_details()
        {
            GivenAddResult(false);
            GivenValidMediaInfo(Quality.Bluray1080p, "5.1", 6, "dts", "Progressive");

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.UpdateCollectionItem(
                      42,
                      It.Is<PunchPlayCollectionItemUpdateResource>(r =>
                          r.Resolution == "1080p" &&
                          r.Hdr == null &&
                          r.Status == "owned"),
                      "access"),
                  Times.Once());
        }

        [Test]
        public void should_add_one_item_per_season_on_import_complete()
        {
            var files = Builder<EpisodeFile>.CreateListOfSize(3)
                                            .All()
                                            .With(f => f.Quality = new QualityModel(Quality.HDTV720p))
                                            .With(f => f.MediaInfo = null)
                                            .TheFirst(2)
                                            .With(f => f.SeasonNumber = 1)
                                            .TheLast(1)
                                            .With(f => f.SeasonNumber = 2)
                                            .Build()
                                            .ToList();

            Subject.OnImportComplete(new ImportCompleteMessage { Series = _series, EpisodeFiles = files });

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.IsAny<PunchPlayCollectionItemResource>(), It.IsAny<string>()), Times.Exactly(2));
        }

        [Test]
        public void should_look_up_tmdb_id_if_series_has_none()
        {
            _series.TmdbId = 0;

            Mocker.GetMock<IPunchPlayProxy>()
                  .Setup(s => s.GetTmdbIdForTvdbId(_series.TvdbId, It.IsAny<string>()))
                  .Returns(TmdbId);

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r => r.SourceId == TmdbId), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_not_add_if_tmdb_id_cannot_be_found()
        {
            _series.TmdbId = 0;

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.IsAny<PunchPlayCollectionItemResource>(), It.IsAny<string>()), Times.Never());

            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_add_series_as_wanted_without_season()
        {
            Subject.OnSeriesAdd(new SeriesAddMessage { Series = _series });

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.Is<PunchPlayCollectionItemResource>(r =>
                      r.Season == null &&
                      r.Status == "wanted"),
                  It.IsAny<string>()),
                  Times.Once());
        }

        [Test]
        public void should_not_remove_season_when_file_is_upgraded()
        {
            Subject.OnEpisodeFileDelete(new EpisodeDeleteMessage
            {
                Series = _series,
                EpisodeFile = _downloadMessage.EpisodeFile,
                Reason = DeleteMediaFileReason.Upgrade
            });

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.GetShowCollection(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_not_remove_season_while_it_still_has_files()
        {
            Mocker.GetMock<IMediaFileService>()
                  .Setup(s => s.GetFilesBySeason(_series.Id, 2))
                  .Returns(new List<EpisodeFile> { new EpisodeFile() });

            Subject.OnEpisodeFileDelete(new EpisodeDeleteMessage
            {
                Series = _series,
                EpisodeFile = _downloadMessage.EpisodeFile,
                Reason = DeleteMediaFileReason.Manual
            });

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RemoveFromCollection(It.IsAny<int>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_remove_only_matching_season_when_last_file_is_deleted()
        {
            Mocker.GetMock<IMediaFileService>()
                  .Setup(s => s.GetFilesBySeason(_series.Id, 2))
                  .Returns(new List<EpisodeFile>());

            GivenCollection(
                new PunchPlayCollectionListItemResource { Id = 1, TmdbId = TmdbId, Season = 1, Format = "digital" },
                new PunchPlayCollectionListItemResource { Id = 2, TmdbId = TmdbId, Season = 2, Format = "digital" },
                new PunchPlayCollectionListItemResource { Id = 3, TmdbId = TmdbId, Season = 2, Format = "bluray" },
                new PunchPlayCollectionListItemResource { Id = 4, TmdbId = 999, Season = 2, Format = "digital" });

            Subject.OnEpisodeFileDelete(new EpisodeDeleteMessage
            {
                Series = _series,
                EpisodeFile = _downloadMessage.EpisodeFile,
                Reason = DeleteMediaFileReason.Manual
            });

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RemoveFromCollection(2, It.IsAny<string>()), Times.Once());

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RemoveFromCollection(It.IsAny<int>(), It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_remove_all_digital_items_for_series_when_series_is_deleted()
        {
            GivenCollection(
                new PunchPlayCollectionListItemResource { Id = 1, TmdbId = TmdbId, Season = 1, Format = "digital" },
                new PunchPlayCollectionListItemResource { Id = 2, TmdbId = TmdbId, Season = 2, Format = "digital" },
                new PunchPlayCollectionListItemResource { Id = 3, TmdbId = TmdbId, Season = 2, Format = "bluray" });

            Subject.OnSeriesDelete(new SeriesDeleteMessage(_series, false));

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RemoveFromCollection(It.IsAny<int>(), It.IsAny<string>()), Times.Exactly(2));

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RemoveFromCollection(3, It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_refresh_and_save_token_if_expiring()
        {
            ((PunchPlaySettings)_definition.Settings).Expires = DateTime.UtcNow.AddMinutes(1);

            Mocker.GetMock<INotificationRepository>()
                  .Setup(s => s.Get(1))
                  .Returns(_definition);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Setup(s => s.RefreshAuthToken("refresh"))
                  .Returns(new PunchPlayAuthRefreshResource { AccessToken = "new-access", RefreshToken = "new-refresh", ExpiresIn = 3600 });

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RefreshAuthToken("refresh"), Times.Once());

            Mocker.GetMock<INotificationRepository>()
                  .Verify(v => v.UpdateSettings(It.Is<NotificationDefinition>(d => ((PunchPlaySettings)d.Settings).RefreshToken == "new-refresh")), Times.Once());

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.IsAny<PunchPlayCollectionItemResource>(), "new-access"), Times.Once());
        }

        [Test]
        public void should_use_stored_token_if_already_refreshed_elsewhere()
        {
            ((PunchPlaySettings)_definition.Settings).Expires = DateTime.UtcNow.AddMinutes(1);

            Mocker.GetMock<INotificationRepository>()
                  .Setup(s => s.Get(1))
                  .Returns(new NotificationDefinition
                  {
                      Id = 1,
                      Settings = new PunchPlaySettings
                      {
                          AccessToken = "stored-access",
                          RefreshToken = "stored-refresh",
                          Expires = DateTime.UtcNow.AddHours(1)
                      }
                  });

            Subject.OnDownload(_downloadMessage);

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.RefreshAuthToken(It.IsAny<string>()), Times.Never());

            Mocker.GetMock<IPunchPlayProxy>()
                  .Verify(v => v.AddToCollection(It.IsAny<PunchPlayCollectionItemResource>(), "stored-access"), Times.Once());
        }
    }
}
