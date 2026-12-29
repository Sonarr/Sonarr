using System.Collections.Generic;
using System.IO;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Extras.Subtitles;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Extras.Subtitles
{
    [TestFixture]
    public class SubtitleServiceFixture : CoreTest<SubtitleService>
    {
        private Series _series;
        private EpisodeFile _episodeFile;
        private LocalEpisode _localEpisode;

        private string _seriesFolder;
        private string _episodeFolder;

        [SetUp]
        public void Setup()
        {
            _seriesFolder = @"C:\Test\TV\Series Title".AsOsAgnostic();
            _episodeFolder = @"C:\Test\Unsorted TV\Series.Title.S01".AsOsAgnostic();

            _series = Builder<Series>.CreateNew()
                                     .With(s => s.Path = _seriesFolder)
                                     .Build();

            var episodes = Builder<Episode>.CreateListOfSize(1)
                                           .All()
                                           .With(e => e.SeasonNumber = 1)
                                           .Build()
                                           .ToList();

            _episodeFile = Builder<EpisodeFile>.CreateNew()
                                               .With(f => f.Path = Path.Combine(_series.Path, "Season 1", "Series Title - S01E01.mkv").AsOsAgnostic())
                                               .With(f => f.RelativePath = @"Season 1\Series Title - S01E01.mkv".AsOsAgnostic())
                                               .Build();

            _localEpisode = Builder<LocalEpisode>.CreateNew()
                                                 .With(l => l.Series = _series)
                                                 .With(l => l.Episodes = episodes)
                                                 .With(l => l.Path = Path.Combine(_episodeFolder, "Series.Title.S01E01.mkv").AsOsAgnostic())
                                                 .With(l => l.FileEpisodeInfo = new ParsedEpisodeInfo
                                                 {
                                                     SeasonNumbers = [1],
                                                     EpisodeNumbers = new[] { 1 }
                                                 })
                                                 .Build();

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetParentFolder(It.IsAny<string>()))
                  .Returns((string path) => Directory.GetParent(path).FullName);

            Mocker.GetMock<IDetectSample>().Setup(s => s.IsSample(It.IsAny<Series>(), It.IsAny<string>(), It.IsAny<bool>()))
                  .Returns(DetectSampleResult.NotSample);
        }

        [Test]
        [TestCase("Series.Title.S01E01.en.nfo")]
        public void should_not_import_non_subtitle_file(string filePath)
        {
            var files = new List<string> { Path.Combine(_episodeFolder, filePath).AsOsAgnostic() };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).ToList();

            results.Count.Should().Be(0);
        }

        [Test]
        [TestCase("Series Title - S01E01.srt", "Series Title - S01E01.srt")]
        [TestCase("Series.Title.S01E01.en.srt", "Series Title - S01E01.en.srt")]
        [TestCase("Series.Title.S01E01.english.srt", "Series Title - S01E01.en.srt")]
        [TestCase("Series-Title-S01E01-fr-cc.srt", "Series Title - S01E01.fr.cc.srt")]
        [TestCase("Series Title S01E01_en_sdh_forced.srt", "Series Title - S01E01.en.sdh.forced.srt")]
        [TestCase("Series_Title_S01E01 en.srt", "Series Title - S01E01.en.srt")]
        [TestCase(@"Subs\S01E01.en.srt", "Series Title - S01E01.en.srt")]
        [TestCase(@"Subs\Series.Title.S01E01\2_en.srt", "Series Title - S01E01.en.srt")]
        [TestCase("Series.Title.S01E01.pt-BR.srt", "Series Title - S01E01.pt-BR.srt")]
        [TestCase("Series.Title.S01E01.pt.srt", "Series Title - S01E01.pt.srt")]
        [TestCase("Series.Title.S01E01.es-MX.forced.srt", "Series Title - S01E01.es-MX.forced.srt")]
        [TestCase("Series.Title.S01E01.es.srt", "Series Title - S01E01.es.srt")]
        [TestCase("Series.Title.S01E01.EN-gb.srt", "Series Title - S01E01.en-GB.srt")]
        [TestCase("Series.Title.S01E01.fr-CA.sdh.ass", "Series Title - S01E01.fr-CA.sdh.ass")]
        [TestCase("Series.Title.S01E01.de-AT.forced.srt", "Series Title - S01E01.de-AT.forced.srt")]
        public void should_import_matching_subtitle_file(string filePath, string expectedOutputPath)
        {
            var files = new List<string> { Path.Combine(_episodeFolder, filePath).AsOsAgnostic() };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).ToList();

            results.Count.Should().Be(1);

            results[0].RelativePath.AsOsAgnostic().PathEquals(Path.Combine("Season 1", expectedOutputPath).AsOsAgnostic()).Should().Be(true);
        }

        [TestCase("pt-BR", "Portuguese", "BR", "Portuguese (Brazil)")]
        [TestCase("es-MX", "Spanish", "MX", "Spanish (Latino)")]
        [TestCase("en-GB", "English", "GB", "English")]
        [TestCase("fr-CA", "French", "CA", "French")]
        [TestCase("de-AT", "German", "AT", "German")]
        public void should_replace_stale_base_language_and_remove_region_mistaken_for_title(string code, string storedLanguage, string region, string expectedLanguage)
        {
            var subtitle = RenameExistingSubtitle($".{code}.srt", storedLanguage, region);

            AssertRenamedSubtitle(subtitle, $".{code}.srt", expectedLanguage, null);
        }

        [TestCase("PT-br", "pt-BR", "Portuguese (Brazil)")]
        [TestCase("ES-mx", "es-MX", "Spanish (Latino)")]
        [TestCase("EN-gb", "en-GB", "English")]
        [TestCase("FR-ca", "fr-CA", "French")]
        [TestCase("DE-at", "de-AT", "German")]
        public void should_merge_filename_flags_with_flags_already_stored_for_a_regional_subtitle(string inputCode, string outputCode, string expectedLanguage)
        {
            var subtitle = RenameExistingSubtitle($".{inputCode}.forced.sdh.ass", "Unknown", null, "default", "forced");

            AssertRenamedSubtitle(subtitle, $".{outputCode}.default.forced.sdh.ass", expectedLanguage, null, "default", "forced", "sdh");
        }

        [TestCase("pt-BR", "Portuguese", "BR", "Portuguese (Brazil)")]
        [TestCase("es-MX", "Spanish", "MX", "Spanish (Latino)")]
        [TestCase("en-GB", "English", "GB", "English")]
        [TestCase("fr-CA", "French", "CA", "French")]
        [TestCase("de-AT", "German", "AT", "German")]
        [TestCase("pt-BR", "Unknown", "Commentary", "Portuguese (Brazil)")]
        [TestCase("es-MX", "Unknown", "Commentary", "Spanish (Latino)")]
        [TestCase("en-GB", "Unknown", "Commentary", "English")]
        [TestCase("fr-CA", "Unknown", "Commentary", "French")]
        [TestCase("de-AT", "Unknown", "Commentary", "German")]
        public void should_keep_an_explicit_title_when_recovering_regional_language(string code, string storedLanguage, string title, string expectedLanguage)
        {
            var suffix = $".{title}.{code}.srt";
            var subtitle = RenameExistingSubtitle(suffix, storedLanguage, title);

            AssertRenamedSubtitle(subtitle, suffix, expectedLanguage, title);
        }

        [TestCase("pt-BR", "Portuguese (Brazil)")]
        [TestCase("es-MX", "Spanish (Latino)")]
        [TestCase("en-GB", "English")]
        [TestCase("fr-CA", "French")]
        [TestCase("de-AT", "German")]
        public void should_keep_metadata_when_the_region_is_already_stored(string code, string language)
        {
            var suffix = $".Commentary.{code}.forced.ass";
            var subtitle = RenameExistingSubtitle(suffix, language, "Commentary", "forced");

            AssertRenamedSubtitle(subtitle, suffix, language, "Commentary", "forced");
        }

        [TestCase(".pt.srt", "Portuguese", null)]
        [TestCase(".es.srt", "Spanish", null)]
        [TestCase(".fr.srt", "French", null)]
        [TestCase(".zh.srt", "Chinese", null)]
        [TestCase(".BR.pt.srt", "Portuguese", "BR")]
        [TestCase(".MX.es.srt", "Spanish", "MX")]
        [TestCase(".GB.en.srt", "English", "GB")]
        [TestCase(".CA.fr.srt", "French", "CA")]
        [TestCase(".AT.de.srt", "German", "AT")]
        public void should_keep_base_languages_and_titles_without_a_known_regional_suffix(string suffix, string language, string title)
        {
            var subtitle = RenameExistingSubtitle(suffix, language, title);

            AssertRenamedSubtitle(subtitle, suffix, language, title);
        }

        [TestCase(".pt-BR.en.srt", "English", ".en.srt")]
        [TestCase(".es-MX.ja.ass", "Japanese", ".ja.ass")]
        [TestCase(".en-GB.fr.srt", "French", ".fr.srt")]
        [TestCase(".fr-CA.zh.ass", "Chinese", ".zh.ass")]
        [TestCase(".de-AT.es.srt", "Spanish", ".es.srt")]
        public void should_use_the_terminal_language_instead_of_a_regional_code_earlier_in_the_filename(string originalSuffix, string language, string expectedSuffix)
        {
            var subtitle = RenameExistingSubtitle(originalSuffix, language, null);

            AssertRenamedSubtitle(subtitle, expectedSuffix, language, null);
        }

        [Test]
        public void should_keep_distinct_languages_when_importing_subtitles_for_the_same_episode()
        {
            var suffixes = new Dictionary<string, string>
            {
                { ".pt.srt", ".pt.srt" },
                { ".PT-br.srt", ".pt-BR.srt" },
                { ".pt-BR.forced.sdh.ass", ".pt-BR.forced.sdh.ass" },
                { ".es.srt", ".es.srt" },
                { ".ES-mx.srt", ".es-MX.srt" },
                { ".es-MX.forced.ass", ".es-MX.forced.ass" },
                { ".eng.srt", ".en.srt" },
                { ".en-GB.srt", ".en-GB.srt" },
                { ".en-US.srt", ".en-US.srt" },
                { ".fra.srt", ".fr.srt" },
                { ".fr-CA.srt", ".fr-CA.srt" },
                { ".jpn.ass", ".ja.ass" },
                { ".deu.srt", ".de.srt" },
                { ".de-AT.srt", ".de-AT.srt" },
                { ".zho.srt", ".zh.srt" },
                { ".ara.srt", ".ar.srt" }
            };
            var files = suffixes.Keys.Select(suffix => Path.Combine(_episodeFolder, "Series.Title.S01E01" + suffix)).ToList();

            var names = Subject.ImportFiles(_localEpisode, _episodeFile, files, true)
                               .Select(file => Path.GetFileName(file.RelativePath));

            names.Should().BeEquivalentTo(suffixes.Values.Select(suffix => "Series Title - S01E01" + suffix));
        }

        [TestCase("pt", "pt-BR")]
        [TestCase("es", "es-MX")]
        [TestCase("en", "en-GB")]
        [TestCase("fr", "fr-CA")]
        [TestCase("de", "de-AT")]
        public void should_number_duplicate_regional_subtitles_separately_from_the_base_language(string baseCode, string regionalCode)
        {
            var files = new List<string>
            {
                Path.Combine(_episodeFolder, $"Series.Title.S01E01.{baseCode}.srt"),
                Path.Combine(_episodeFolder, $"Series.Title.S01E01.First.{regionalCode}.srt"),
                Path.Combine(_episodeFolder, $"Series.Title.S01E01.Second.{regionalCode}.srt")
            };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).Cast<SubtitleFile>().ToList();

            var namesAndCopies = results.Select(file => (Path.GetFileName(file.RelativePath), file.Copy));
            namesAndCopies.Should().BeEquivalentTo(new[]
            {
                ($"Series Title - S01E01.{baseCode}.srt", 0),
                ($"Series Title - S01E01.1.{regionalCode}.srt", 1),
                ($"Series Title - S01E01.2.{regionalCode}.srt", 2)
            });
        }

        [Test]
        public void should_keep_regional_and_base_subtitles_distinct_across_two_renames()
        {
            var files = new[]
            {
                (Suffix: ".pt.srt", Language: Language.Portuguese, Title: (string)null),
                (Suffix: ".pt-BR.srt", Language: Language.Portuguese, Title: "BR"),
                (Suffix: ".pt-BR.forced.ass", Language: Language.Unknown, Title: (string)null),
                (Suffix: ".es.srt", Language: Language.Spanish, Title: (string)null),
                (Suffix: ".es-MX.srt", Language: Language.Unknown, Title: "MX"),
                (Suffix: ".es-MX.sdh.ass", Language: Language.Unknown, Title: (string)null),
                (Suffix: ".en.srt", Language: Language.English, Title: (string)null),
                (Suffix: ".en-GB.srt", Language: Language.English, Title: "GB"),
                (Suffix: ".en-US.srt", Language: Language.English, Title: "US"),
                (Suffix: ".fr.srt", Language: Language.French, Title: (string)null),
                (Suffix: ".fr-CA.srt", Language: Language.French, Title: "CA"),
                (Suffix: ".de.srt", Language: Language.German, Title: (string)null),
                (Suffix: ".de-AT.srt", Language: Language.German, Title: "AT"),
                (Suffix: ".zh.srt", Language: Language.Chinese, Title: (string)null)
            };
            var subtitles = files.Select(file => new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = Path.Combine("Season 1", "Old.Series.S01E01" + file.Suffix),
                Language = file.Language,
                Title = file.Title,
                Extension = Path.GetExtension(file.Suffix)
            }).ToList();
            Mocker.GetMock<ISubtitleFileService>()
                  .Setup(s => s.GetFilesBySeries(_series.Id))
                  .Returns(subtitles);

            foreach (var basename in new[] { "Series Title - S01E01", "Series Title - S01E01 - New" })
            {
                _episodeFile.RelativePath = Path.Combine("Season 1", basename + ".mkv");

                var names = Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile })
                                   .Select(file => Path.GetFileName(file.RelativePath));

                names.Should().BeEquivalentTo(files.Select(file => basename + file.Suffix));
            }
        }

        [TestCase("pt-BR", "Portuguese", "BR", "Portuguese (Brazil)")]
        [TestCase("es-MX", "Spanish", "MX", "Spanish (Latino)")]
        [TestCase("en-GB", "English", "GB", "English")]
        [TestCase("fr-CA", "French", "CA", "French")]
        [TestCase("de-AT", "German", "AT", "German")]
        public void should_keep_existing_copy_number_when_recovering_regional_language(string code, string storedLanguage, string storedTitle, string regionalLanguage)
        {
            var unnumberedSubtitle = new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = Path.Combine("Season 1", $"Old.Series.S01E01.{code}.srt"),
                Language = (Language)storedLanguage,
                Title = storedTitle,
                Extension = ".srt"
            };
            var numberedSubtitle = new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = Path.Combine("Season 1", $"Old.Series.S01E01.1.{code}.srt"),
                Language = (Language)regionalLanguage,
                Copy = 1,
                Extension = ".srt"
            };
            Mocker.GetMock<ISubtitleFileService>()
                  .Setup(s => s.GetFilesBySeries(_series.Id))
                  .Returns(new List<SubtitleFile> { unnumberedSubtitle, numberedSubtitle });

            var renamed = Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile }).ToList();

            renamed.Should().HaveCount(2);
            Path.GetFileName(numberedSubtitle.RelativePath).Should().Be($"Series Title - S01E01.1.{code}.srt");
            Path.GetFileName(unnumberedSubtitle.RelativePath).Should().Be($"Series Title - S01E01.2.{code}.srt");
        }

        [Test]
        public void should_import_multiple_subtitle_files_per_language()
        {
            var files = new List<string>
            {
                Path.Combine(_episodeFolder, "Series.Title.S01E01.en.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Series.Title.S01E01.eng.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Subs", "Series_Title_S01E01_en_forced.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Subs", "Series.Title.S01E01", "2_fr.srt").AsOsAgnostic()
            };

            var expectedOutputs = new string[]
            {
                "Series Title - S01E01.1.en.srt",
                "Series Title - S01E01.2.en.srt",
                "Series Title - S01E01.en.forced.srt",
                "Series Title - S01E01.fr.srt",
            };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).ToList();

            results.Count.Should().Be(expectedOutputs.Length);

            for (var i = 0; i < expectedOutputs.Length; i++)
            {
                results[i].RelativePath.AsOsAgnostic().PathEquals(Path.Combine("Season 1", expectedOutputs[i]).AsOsAgnostic()).Should().Be(true);
            }
        }

        [Test]
        public void should_import_multiple_subtitle_files_per_language_with_tags()
        {
            var files = new List<string>
            {
                Path.Combine(_episodeFolder, "Series.Title.S01E01.en.forced.cc.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Series.Title.S01E01.other.en.forced.cc.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Series.Title.S01E01.en.forced.sdh.srt").AsOsAgnostic(),
                Path.Combine(_episodeFolder, "Series.Title.S01E01.en.forced.default.srt").AsOsAgnostic(),
            };

            var expectedOutputs = new[]
            {
                "Series Title - S01E01.1.en.forced.cc.srt",
                "Series Title - S01E01.2.en.forced.cc.srt",
                "Series Title - S01E01.en.forced.sdh.srt",
                "Series Title - S01E01.en.forced.default.srt"
            };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).ToList();

            results.Count.Should().Be(expectedOutputs.Length);

            for (var i = 0; i < expectedOutputs.Length; i++)
            {
                results[i].RelativePath.AsOsAgnostic().PathEquals(Path.Combine("Season 1", expectedOutputs[i]).AsOsAgnostic()).Should().Be(true);
            }
        }

        [Test]
        [TestCase("sub.srt", "Series Title - S01E01.srt")]
        [TestCase(@"Subs\2_en.srt", "Series Title - S01E01.en.srt")]
        public void should_import_unmatching_subtitle_file_if_only_episode(string filePath, string expectedOutputPath)
        {
            var subtitleFile = Path.Combine(_episodeFolder, filePath).AsOsAgnostic();

            var sampleFile = Path.Combine(_series.Path, "Season 1", "Series Title - S01E01.sample.mkv").AsOsAgnostic();

            var videoFiles = new string[]
            {
                _localEpisode.Path,
                sampleFile
            };

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFiles(It.IsAny<string>(), true))
                  .Returns(videoFiles);

            Mocker.GetMock<IDetectSample>().Setup(s => s.IsSample(It.IsAny<Series>(), sampleFile, It.IsAny<bool>()))
                  .Returns(DetectSampleResult.Sample);

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, new List<string> { subtitleFile }, true).ToList();

            results.Count.Should().Be(1);

            results[0].RelativePath.AsOsAgnostic().PathEquals(Path.Combine("Season 1", expectedOutputPath).AsOsAgnostic()).Should().Be(true);

            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        [TestCase("sub.srt")]
        [TestCase(@"Subs\2_en.srt")]
        public void should_not_import_unmatching_subtitle_file_if_multiple_episodes(string filePath)
        {
            var subtitleFile = Path.Combine(_episodeFolder, filePath).AsOsAgnostic();

            var videoFiles = new string[]
            {
                _localEpisode.Path,
                Path.Combine(_series.Path, "Season 1", "Series Title - S01E01.sample.mkv").AsOsAgnostic()
            };

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFiles(It.IsAny<string>(), true))
                  .Returns(videoFiles);

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, new List<string> { subtitleFile }, true).ToList();

            results.Count.Should().Be(0);
        }

        private SubtitleFile RenameExistingSubtitle(string suffix, string storedLanguage, string storedTitle, params string[] storedTags)
        {
            var subtitle = new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = Path.Combine("Season 1", "Old.Series.S01E01" + suffix),
                Language = (Language)storedLanguage,
                Title = storedTitle,
                Extension = Path.GetExtension(suffix),
                LanguageTags = storedTags.ToList()
            };
            var service = Mocker.GetMock<ISubtitleFileService>();
            service.Setup(s => s.GetFilesBySeries(_series.Id)).Returns(new List<SubtitleFile> { subtitle });

            var result = (SubtitleFile)Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile }).Single();

            service.Verify(s => s.Upsert(It.Is<List<SubtitleFile>>(files => files.Count == 1 && files[0] == result)), Times.Once());

            return result;
        }

        private static void AssertRenamedSubtitle(SubtitleFile subtitle, string suffix, string language, string title, params string[] tags)
        {
            Path.GetFileName(subtitle.RelativePath).Should().Be("Series Title - S01E01" + suffix);
            subtitle.Language.Should().Be((Language)language);
            subtitle.Title.Should().Be(title);
            subtitle.LanguageTags.Should().Equal(tags);
        }
    }
}
