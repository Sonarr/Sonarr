using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport.Specifications;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.MediaFiles.EpisodeImport.Specifications
{
    [TestFixture]
    public class ExtraLanguageCopySpecificationFixture : CoreTest<ExtraLanguageCopySpecification>
    {
        private LocalEpisode _localEpisode;
        private EpisodeFile _existingFile;

        [SetUp]
        public void Setup()
        {
            _existingFile = new EpisodeFile { Id = 1, Languages = new List<Language> { Language.English } };

            _localEpisode = new LocalEpisode
            {
                Path = "/tv/Series/Season 01/Series - S01E01 - Pilot WEBDL-1080p [DA]-GRP.mkv",
                ExistingFile = true,
                Languages = new List<Language> { Language.Danish },
                Series = new Series { Id = 1, WantedLanguages = new List<Language> { Language.English } },
                Episodes = new List<Episode>
                {
                    new Episode { Id = 10, EpisodeFileId = 1, EpisodeFile = new LazyLoaded<EpisodeFile>(_existingFile) }
                }
            };
        }

        [Test]
        public void should_reject_extra_language_copy_in_series_folder()
        {
            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_accept_when_series_keeps_a_file_per_language()
        {
            _localEpisode.Series.WantedLanguages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_new_downloads()
        {
            _localEpisode.ExistingFile = false;

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_file_without_language_tag_in_name()
        {
            _localEpisode.Path = "/tv/Series/Season 01/Series - S01E01 - Pilot WEBDL-1080p-GRP.mkv";

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_when_file_has_the_existing_files_languages()
        {
            _localEpisode.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_copy_without_the_wanted_language_when_existing_file_has_it()
        {
            _existingFile.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_accept_wanted_language_file_when_existing_file_does_not_have_it()
        {
            _existingFile.Languages = new List<Language> { Language.Danish };
            _localEpisode.Languages = new List<Language> { Language.English };
            _localEpisode.Path = "/tv/Series/Season 01/Series - S01E01 - Pilot WEBDL-1080p [EN]-GRP.mkv";

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_copy_missing_a_language_of_existing_file_when_no_language_is_wanted()
        {
            _localEpisode.Series.WantedLanguages = new List<Language>();
            _existingFile.Languages = new List<Language> { Language.English, Language.Danish };

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeFalse();
        }

        [Test]
        public void should_accept_when_episode_has_no_file()
        {
            _localEpisode.Episodes[0].EpisodeFileId = 0;

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }

        [Test]
        public void should_accept_when_languages_are_unknown()
        {
            _localEpisode.Languages = new List<Language> { Language.Unknown };

            Subject.IsSatisfiedBy(_localEpisode, null).Accepted.Should().BeTrue();
        }
    }
}
