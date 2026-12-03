using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.CustomFormats;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotServiceFixture : CoreTest<LanguageSlotService>
    {
        private Series _series;
        private Episode _episode;
        private List<EpisodeFile> _files;
        private List<AdditionalEpisodeFile> _links;

        [SetUp]
        public void Setup()
        {
            CustomFormatsTestHelpers.GivenCustomFormats();

            _series = new Series
            {
                Id = 1,
                Title = "Series",
                Path = "/tv/Series",
                OriginalLanguage = Language.English,
                WantedLanguages = new List<Language> { Language.English, Language.Danish },
                QualityProfile = new QualityProfile
                {
                    UpgradeAllowed = true,
                    Cutoff = Quality.Bluray1080p.Id,
                    Items = Qualities.QualityFixture.GetDefaultQualities(),
                    FormatItems = CustomFormatsTestHelpers.GetSampleFormatItems("None"),
                    MinFormatScore = 0,
                }
            };

            _episode = new Episode { Id = 10, SeriesId = 1, SeasonNumber = 1, EpisodeNumber = 1 };
            _files = new List<EpisodeFile>();
            _links = new List<AdditionalEpisodeFile>();

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodes(It.IsAny<IEnumerable<int>>()))
                  .Returns<IEnumerable<int>>(ids => ids.Contains(_episode.Id) ? new List<Episode> { CloneEpisode() } : new List<Episode>());

            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetByEpisodeIds(It.IsAny<List<int>>()))
                  .Returns<List<int>>(ids => _links.Where(l => ids.Contains(l.EpisodeId)).ToList());

            Mocker.GetMock<IMediaFileService>()
                  .Setup(s => s.GetFiles(It.IsAny<IEnumerable<int>>()))
                  .Returns<IEnumerable<int>>(ids => _files.Where(f => ids.Contains(f.Id)).ToList());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<EpisodeFile>(), It.IsAny<Series>()))
                  .Returns(new List<CustomFormat>());

            Mocker.GetMock<ICustomFormatCalculationService>()
                  .Setup(s => s.ParseCustomFormat(It.IsAny<EpisodeFile>()))
                  .Returns(new List<CustomFormat>());
        }

        private Episode CloneEpisode()
        {
            return _episode.ShallowClone();
        }

        private EpisodeFile GivenFile(int id, Quality quality, params Language[] languages)
        {
            var file = new EpisodeFile
            {
                Id = id,
                SeriesId = _series.Id,
                RelativePath = $"Season 1/file{id}.mkv",
                Quality = new QualityModel(quality),
                Languages = languages.ToList(),
                DateAdded = DateTime.UtcNow
            };

            _files.Add(file);

            if (_episode.EpisodeFileId == 0)
            {
                _episode.EpisodeFileId = id;
                _episode.EpisodeFile = file;
            }
            else
            {
                _links.Add(new AdditionalEpisodeFile { SeriesId = _series.Id, EpisodeId = _episode.Id, EpisodeFileId = id });
            }

            return file;
        }

        private RemoteEpisode GivenRelease(Quality quality, params Language[] languages)
        {
            return new RemoteEpisode
            {
                Series = _series,
                Episodes = new List<Episode> { CloneEpisode() },
                Languages = languages.ToList(),
                ParsedEpisodeInfo = new ParsedEpisodeInfo { Quality = new QualityModel(quality), Languages = languages.ToList() },
                CustomFormats = new List<CustomFormat>(),
                Release = new ReleaseInfo { Title = "Series.S01E01" }
            };
        }

        private LocalEpisode GivenLocalEpisode(Quality quality, params Language[] languages)
        {
            return new LocalEpisode
            {
                Series = _series,
                Episodes = new List<Episode> { CloneEpisode() },
                Languages = languages.ToList(),
                Quality = new QualityModel(quality),
                CustomFormats = new List<CustomFormat>()
            };
        }

        [Test]
        public void should_not_change_episodes_when_series_has_a_single_wanted_language()
        {
            _series.WantedLanguages = new List<Language> { Language.English };
            GivenFile(1, Quality.HDTV720p, Language.English);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.Danish);
            var episodes = remoteEpisode.Episodes;

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Should().BeSameAs(episodes);
            Mocker.GetMock<IMediaFileService>().Verify(s => s.GetFiles(It.IsAny<IEnumerable<int>>()), Times.Never());
        }

        [Test]
        public void should_treat_episode_as_missing_when_release_language_slot_has_no_file()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(0);
            remoteEpisode.Episodes.Single().Id.Should().Be(_episode.Id);
        }

        [Test]
        public void should_not_modify_the_original_episode_objects()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.Danish);
            var original = remoteEpisode.Episodes.Single();

            Subject.ApplySlotView(remoteEpisode);

            original.EpisodeFileId.Should().Be(1);
        }

        [Test]
        public void should_compare_against_file_in_same_language_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            var remoteEpisode = GivenRelease(Quality.HDTV1080p, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(danish.Id);
            remoteEpisode.Episodes.Single().EpisodeFile.Value.Should().BeSameAs(danish);
        }

        [Test]
        public void should_use_media_info_audio_languages_for_existing_file()
        {
            var multi = GivenFile(1, Quality.Bluray1080p, Language.English);
            multi.MediaInfo = new MediaInfoModel
            {
                AudioStreams = new List<MediaInfoAudioStreamModel>
                {
                    new() { Language = "eng" },
                    new() { Language = "dan" }
                }
            };

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(multi.Id);
        }

        [Test]
        public void should_compare_multi_language_release_against_weakest_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            var danish = GivenFile(2, Quality.SDTV, Language.Danish);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.English, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(danish.Id);
        }

        [Test]
        public void should_treat_multi_language_release_as_missing_if_any_slot_is_empty()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.English, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(0);
        }

        [Test]
        public void should_use_best_file_of_a_slot()
        {
            GivenFile(1, Quality.SDTV, Language.Danish);
            var best = GivenFile(2, Quality.Bluray1080p, Language.English, Language.Danish);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.Danish);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(best.Id);
        }

        [Test]
        public void should_map_original_language_in_wanted_languages()
        {
            _series.WantedLanguages = new List<Language> { Language.Original, Language.Danish };
            GivenFile(1, Quality.Bluray1080p, Language.Danish);

            var remoteEpisode = GivenRelease(Quality.HDTV720p, Language.English);

            Subject.ApplySlotView(remoteEpisode);

            remoteEpisode.Episodes.Single().EpisodeFileId.Should().Be(0);
        }

        [Test]
        public void should_not_replace_file_for_other_language_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);

            Subject.GetFilesToReplace(GivenLocalEpisode(Quality.Bluray1080p, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_replace_worse_file_in_same_language_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);
            var danish = GivenFile(2, Quality.HDTV720p, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalEpisode(Quality.Bluray1080p, Language.Danish))
                   .Should().ContainSingle(f => f.Id == danish.Id);
        }

        [Test]
        public void should_not_replace_file_that_also_fills_another_slot()
        {
            GivenFile(1, Quality.HDTV720p, Language.English, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalEpisode(Quality.Bluray1080p, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_not_replace_better_file_in_same_slot()
        {
            GivenFile(1, Quality.Bluray1080p, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalEpisode(Quality.HDTV720p, Language.English, Language.Danish)).Should().BeEmpty();
        }

        [Test]
        public void should_replace_all_single_language_files_with_better_multi_language_file()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);
            GivenFile(2, Quality.HDTV720p, Language.Danish);

            Subject.GetFilesToReplace(GivenLocalEpisode(Quality.Bluray1080p, Language.English, Language.Danish))
                   .Select(f => f.Id).Should().BeEquivalentTo(new[] { 1, 2 });
        }

        [Test]
        public void should_return_additional_file_ids_by_episode()
        {
            Mocker.GetMock<IAdditionalEpisodeFileRepository>()
                  .Setup(s => s.GetBySeries(1))
                  .Returns(new List<AdditionalEpisodeFile>
                  {
                      new() { EpisodeId = 10, EpisodeFileId = 2 },
                      new() { EpisodeId = 10, EpisodeFileId = 3 },
                      new() { EpisodeId = 11, EpisodeFileId = 4 }
                  });

            var result = Subject.GetAdditionalEpisodeFileIds(1);

            result[10].Should().BeEquivalentTo(new[] { 2, 3 });
            result[11].Should().BeEquivalentTo(new[] { 4 });
        }

        // Decision engine: the existing upgrade specification runs against the language slot view

        private DownloadSpecDecision EvaluateUpgradeDisk(RemoteEpisode remoteEpisode)
        {
            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.DownloadPropersAndRepacks)
                  .Returns(ProperDownloadTypes.PreferAndUpgrade);

            Mocker.Resolve<UpgradableSpecification>();
            var spec = Mocker.Resolve<UpgradeDiskSpecification>();

            Subject.ApplySlotView(remoteEpisode);

            return spec.IsSatisfiedBy(remoteEpisode, new ReleaseDecisionInformation(false, null));
        }

        [Test]
        public void decision_should_accept_danish_release_when_only_english_file_at_cutoff_exists()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeTrue();
        }

        [Test]
        public void decision_should_reject_english_release_when_english_file_at_cutoff_exists()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.English)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_should_reject_danish_release_that_is_not_an_upgrade_for_danish_file()
        {
            GivenFile(1, Quality.HDTV720p, Language.English);
            GivenFile(2, Quality.HDTV1080p, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_should_accept_danish_release_that_upgrades_danish_file()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English);
            GivenFile(2, Quality.SDTV, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeTrue();
        }

        [Test]
        public void decision_should_reject_any_language_when_multi_language_file_meets_cutoff()
        {
            GivenFile(1, Quality.Bluray1080p, Language.English, Language.Danish);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.English)).Accepted.Should().BeFalse();
        }

        [Test]
        public void decision_single_language_series_should_keep_comparing_against_primary_file()
        {
            _series.WantedLanguages = new List<Language>();
            GivenFile(1, Quality.Bluray1080p, Language.English);

            EvaluateUpgradeDisk(GivenRelease(Quality.HDTV720p, Language.Danish)).Accepted.Should().BeFalse();
        }
    }
}
