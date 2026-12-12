using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.OrganizerTests.FileNameBuilderTests
{
    [TestFixture]
    public class LanguageSlotsFixture : CoreTest<FileNameBuilder>
    {
        private Series _series;
        private List<Episode> _episodes;
        private EpisodeFile _episodeFile;
        private NamingConfig _namingConfig;

        [SetUp]
        public void Setup()
        {
            _series = Builder<Series>
                    .CreateNew()
                    .With(s => s.Title = "Series Title")
                    .With(s => s.OriginalLanguage = Language.English)
                    .With(s => s.WantedLanguages = new List<Language> { Language.English, Language.Danish })
                    .Build();

            _namingConfig = NamingConfig.Default;
            _namingConfig.RenameEpisodes = true;
            _namingConfig.StandardEpisodeFormat = "{Series Title} - S{season:00}E{episode:00} - {Episode Title}";

            Mocker.GetMock<INamingConfigService>()
                  .Setup(c => c.GetConfig()).Returns(_namingConfig);

            _episodes = new List<Episode>
                        {
                            Builder<Episode>.CreateNew()
                                            .With(e => e.Title = "Pilot")
                                            .With(e => e.SeasonNumber = 1)
                                            .With(e => e.EpisodeNumber = 1)
                                            .Build()
                        };

            _episodeFile = new EpisodeFile { Quality = new QualityModel(Quality.HDTV720p), Languages = new List<Language> { Language.Danish } };

            Mocker.GetMock<IQualityDefinitionService>()
                .Setup(v => v.Get(Moq.It.IsAny<Quality>()))
                .Returns<Quality>(v => Quality.DefaultQualityDefinitions.First(c => c.Quality == v));

            Mocker.GetMock<ICustomFormatService>()
                  .Setup(v => v.All())
                  .Returns(new List<CustomFormat>());
        }

        [Test]
        public void should_append_language_slots_for_multi_language_series()
        {
            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 - Pilot [DA]");
        }

        [Test]
        public void should_append_all_filled_slots_for_multi_language_file()
        {
            _episodeFile.Languages = new List<Language> { Language.Danish, Language.English, Language.French };

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 - Pilot [EN+DA]");
        }

        [Test]
        public void should_give_distinct_names_to_files_for_different_slots()
        {
            var danish = Subject.BuildFileName(_episodes, _series, _episodeFile, ".mkv");

            _episodeFile.Languages = new List<Language> { Language.English };

            var english = Subject.BuildFileName(_episodes, _series, _episodeFile, ".mkv");

            danish.Should().NotBe(english);
        }

        [Test]
        public void should_use_language_slots_token_position_when_present()
        {
            _namingConfig.StandardEpisodeFormat = "{Series Title} - S{season:00}E{episode:00} {Language Slots} - {Episode Title}";

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 [DA] - Pilot");
        }

        [Test]
        public void should_not_append_for_single_language_series()
        {
            _series.WantedLanguages = new List<Language> { Language.Danish };

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 - Pilot");
        }

        [Test]
        public void should_render_empty_language_slots_token_for_single_language_series()
        {
            _series.WantedLanguages = new List<Language>();
            _namingConfig.StandardEpisodeFormat = "{Series Title} - S{season:00}E{episode:00} {Language Slots} - {Episode Title}";

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 - Pilot");
        }

        [TestCase("{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full}{-Release Group}", "Series Title - S01E01 - Pilot HDTV-720p [DA]-GRP")]
        [TestCase("{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full} {-Release Group}", "Series Title - S01E01 - Pilot HDTV-720p [DA] -GRP")]
        [TestCase("{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full} {[Release Group]}", "Series Title - S01E01 - Pilot HDTV-720p [DA] [GRP]")]
        [TestCase("{[Release Group]} {Series Title} - S{season:00}E{episode:00} - {Episode Title}", "[GRP] Series Title - S01E01 - Pilot [DA]")]
        public void should_put_language_slots_before_a_trailing_release_group(string format, string expected)
        {
            _episodeFile.ReleaseGroup = "GRP";
            _namingConfig.StandardEpisodeFormat = format;

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be(expected);
        }

        [TestCase("{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full}{-Release Group}")]
        [TestCase("{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full} {[Release Group]}")]
        public void should_parse_release_group_not_language_slots_from_built_name(string format)
        {
            _episodeFile.ReleaseGroup = "GRP";
            _namingConfig.StandardEpisodeFormat = format;

            var name = Subject.BuildFileName(_episodes, _series, _episodeFile);

            NzbDrone.Core.Parser.ReleaseGroupParser.ParseReleaseGroup(name).Should().Be("GRP");
        }

        [Test]
        public void should_not_add_empty_language_slots_when_file_fills_no_slot()
        {
            _episodeFile.ReleaseGroup = "GRP";
            _episodeFile.Languages = new List<Language> { Language.French };
            _namingConfig.StandardEpisodeFormat = "{Series Title} - S{season:00}E{episode:00} - {Episode Title} {Quality Full}{-Release Group}";

            Subject.BuildFileName(_episodes, _series, _episodeFile)
                   .Should().Be("Series Title - S01E01 - Pilot HDTV-720p-GRP");
        }
    }
}
