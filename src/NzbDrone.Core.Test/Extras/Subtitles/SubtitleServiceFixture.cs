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
        public void should_leave_subtitles_at_the_new_video_path_untouched()
        {
            var subtitle = new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = Path.ChangeExtension(_episodeFile.RelativePath, ".pt-BR.srt"),
                Extension = ".srt",
                LanguageTags = new List<string>()
            };

            Mocker.GetMock<ISubtitleFileService>().Setup(service => service.GetFilesBySeries(_series.Id))
                .Returns(new List<SubtitleFile> { subtitle });

            var previousPaths = new Dictionary<int, string> { [_episodeFile.Id] = "Old Release.mkv" };
            Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile }, previousPaths).Should().BeEmpty();

            Mocker.GetMock<IDiskProvider>().Verify(disk => disk.MoveFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never());
        }

        [Test]
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void should_keep_the_existing_rename_fallback_for_an_unmatched_subtitle(bool hasPreviousPaths, bool hasMediaEntry)
        {
            var sourceName = Path.Combine(Path.GetDirectoryName(_episodeFile.RelativePath), "Other Release.en.srt");
            var subtitle = new SubtitleFile
            {
                EpisodeFileId = _episodeFile.Id,
                RelativePath = sourceName,
                Extension = ".srt",
                Language = Language.English,
                LanguageTags = new List<string>()
            };

            Mocker.GetMock<ISubtitleFileService>().Setup(service => service.GetFilesBySeries(_series.Id))
                .Returns(new List<SubtitleFile> { subtitle });

            var previousPaths = hasPreviousPaths ? new Dictionary<int, string>() : null;
            if (hasMediaEntry)
            {
                previousPaths[_episodeFile.Id] = null;
            }

            var moved = Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile }, previousPaths);
            moved.Should().ContainSingle().Which.RelativePath.Should().Be(Path.ChangeExtension(_episodeFile.RelativePath, ".en.srt"));
        }

        [Test]
        [TestCase(".en.srt", ".pt-BR.srt")]
        [TestCase(".pt-BR.srt", ".alt01.pt-BR.srt")]
        [TestCase(".pt-PT.ass", ".pt-BR.forced.srt")]
        [TestCase(".srt", ".es-419.sdh.srt")]
        public void should_preserve_subtitle_suffixes_when_video_is_renamed(string firstSuffix, string secondSuffix)
        {
            var oldStem = Path.Combine("Old Folder", "Old Release");
            var newStem = Path.ChangeExtension(_episodeFile.RelativePath, null);
            var subtitles = new[] { firstSuffix, secondSuffix }
                .Select(suffix => new SubtitleFile
                {
                    EpisodeFileId = _episodeFile.Id,
                    RelativePath = oldStem + suffix,
                    Extension = Path.GetExtension(oldStem + suffix),
                    LanguageTags = new List<string>()
                })
                .ToList();

            Mocker.GetMock<ISubtitleFileService>().Setup(service => service.GetFilesBySeries(_series.Id)).Returns(subtitles);

            var previousPaths = new Dictionary<int, string> { [_episodeFile.Id] = oldStem + ".mkv" };
            var moved = Subject.MoveFilesAfterRename(_series, new List<EpisodeFile> { _episodeFile }, previousPaths).ToList();

            moved.Select(file => file.RelativePath).Should().BeEquivalentTo(newStem + firstSuffix, newStem + secondSuffix);
            foreach (var suffix in new[] { firstSuffix, secondSuffix })
            {
                var source = Path.Combine(_series.Path, oldStem + suffix);
                var destination = Path.Combine(_series.Path, newStem + suffix);
                Mocker.GetMock<IDiskProvider>().Verify(disk => disk.MoveFile(source, destination, false), Times.Once());
            }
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
        public void should_import_matching_subtitle_file(string filePath, string expectedOutputPath)
        {
            var files = new List<string> { Path.Combine(_episodeFolder, filePath).AsOsAgnostic() };

            var results = Subject.ImportFiles(_localEpisode, _episodeFile, files, true).ToList();

            results.Count.Should().Be(1);

            results[0].RelativePath.AsOsAgnostic().PathEquals(Path.Combine("Season 1", expectedOutputPath).AsOsAgnostic()).Should().Be(true);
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
    }
}
