using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotHelperFixture : CoreTest
    {
        private static Series GivenSeries(params Language[] wanted)
        {
            return new Series { OriginalLanguage = Language.English, WantedLanguages = new List<Language>(wanted) };
        }

        [Test]
        public void should_not_be_multi_language_by_default()
        {
            new Series().IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_not_be_multi_language_with_null_wanted_languages()
        {
            new Series { WantedLanguages = null }.IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_not_be_multi_language_with_one_wanted_language()
        {
            GivenSeries(Language.Danish).IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_not_be_multi_language_when_wanted_languages_resolve_to_the_same_language()
        {
            GivenSeries(Language.English, Language.Original, Language.Unknown).IsMultiLanguage().Should().BeFalse();
        }

        [Test]
        public void should_be_multi_language_with_two_wanted_languages()
        {
            GivenSeries(Language.English, Language.Danish).IsMultiLanguage().Should().BeTrue();
        }

        [Test]
        public void should_get_slots_in_wanted_order()
        {
            var series = GivenSeries(Language.Danish, Language.English);

            LanguageSlotHelper.GetSlots(series, new[] { Language.English, Language.French, Language.Danish })
                              .Should().Equal(Language.Danish, Language.English);
        }

        [Test]
        public void should_get_slots_from_media_info_audio_languages_ignoring_commentary()
        {
            var series = GivenSeries(Language.English, Language.Danish, Language.Swedish);
            var file = new EpisodeFile
            {
                Languages = new List<Language> { Language.English },
                MediaInfo = new MediaInfoModel
                {
                    AudioStreams = new List<MediaInfoAudioStreamModel>
                    {
                        new() { Language = "dan" },
                        new() { Language = "swe", Title = "Director's Commentary" }
                    }
                }
            };

            LanguageSlotHelper.GetSlots(series, file).Should().Equal(Language.English, Language.Danish);
        }

        [Test]
        public void should_build_slot_token()
        {
            LanguageSlotHelper.GetSlotToken(new[] { Language.English, Language.Danish }).Should().Be("[EN+DA]");
        }

        [Test]
        public void should_build_empty_slot_token_without_slots()
        {
            LanguageSlotHelper.GetSlotToken(new List<Language>()).Should().BeEmpty();
        }

        [Test]
        public void should_get_episodes_for_primary_and_additional_file()
        {
            var episodes = new List<Episode>
            {
                new Episode { Id = 1, EpisodeFileId = 10 },
                new Episode { Id = 2, EpisodeFileId = 10 },
                new Episode { Id = 3, EpisodeFileId = 11 }
            };

            var additionalEpisodeIds = new[] { new { FileId = 12, EpisodeId = 3 } }.ToLookup(l => l.FileId, l => l.EpisodeId);

            LanguageSlotHelper.GetEpisodesForFile(episodes, 10, additionalEpisodeIds).Select(e => e.Id).Should().BeEquivalentTo(new[] { 1, 2 });
            LanguageSlotHelper.GetEpisodesForFile(episodes, 12, additionalEpisodeIds).Select(e => e.Id).Should().BeEquivalentTo(new[] { 3 });
            LanguageSlotHelper.GetEpisodesForFile(episodes, 11, null).Select(e => e.Id).Should().BeEquivalentTo(new[] { 3 });
        }
    }
}
