using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.DecisionEngineTests
{
    [TestFixture]
    public class WantedLanguagesSpecificationFixture : CoreTest<WantedLanguagesSpecification>
    {
        private RemoteEpisode _remoteEpisode;

        [SetUp]
        public void Setup()
        {
            _remoteEpisode = new RemoteEpisode
            {
                Series = new Series
                {
                    OriginalLanguage = Language.English,
                    WantedLanguages = new List<Language> { Language.English, Language.Danish }
                },
                Languages = new List<Language> { Language.French }
            };
        }

        private DownloadSpecDecision Evaluate()
        {
            return Subject.IsSatisfiedBy(_remoteEpisode, new ReleaseDecisionInformation(false, null));
        }

        [Test]
        public void should_accept_when_series_does_not_use_language_slots()
        {
            _remoteEpisode.Series.WantedLanguages = new List<Language>();

            Evaluate().Accepted.Should().BeTrue();
        }

        [Test]
        public void should_reject_release_without_wanted_language()
        {
            var decision = Evaluate();

            decision.Accepted.Should().BeFalse();
            decision.Reason.Should().Be(DownloadRejectionReason.WantedLanguageNotMatched);
        }

        [Test]
        public void should_accept_release_with_one_wanted_language()
        {
            _remoteEpisode.Languages = new List<Language> { Language.French, Language.Danish };

            Evaluate().Accepted.Should().BeTrue();
        }
    }
}
