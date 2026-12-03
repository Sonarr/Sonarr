using System.Linq;
using NLog;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.DecisionEngine.Specifications
{
    // Only active for series with two or more wanted languages: a release has to fill at least one language slot.
    public class WantedLanguagesSpecification : IDownloadDecisionEngineSpecification
    {
        private readonly Logger _logger;

        public WantedLanguagesSpecification(Logger logger)
        {
            _logger = logger;
        }

        public SpecificationPriority Priority => SpecificationPriority.Default;
        public RejectionType Type => RejectionType.Permanent;

        public DownloadSpecDecision IsSatisfiedBy(RemoteEpisode subject, ReleaseDecisionInformation information)
        {
            var series = subject.Series;

            if (series == null || !series.IsMultiLanguage())
            {
                return DownloadSpecDecision.Accept();
            }

            var slots = LanguageSlotHelper.GetSlots(series, subject.Languages);

            if (!slots.Any())
            {
                var wanted = string.Join(", ", LanguageSlotHelper.GetWantedLanguages(series));
                var languages = string.Join(", ", subject.Languages ?? new System.Collections.Generic.List<Languages.Language>());

                _logger.Debug("Release languages {0} do not match any wanted language ({1}), rejecting.", languages, wanted);

                return DownloadSpecDecision.Reject(DownloadRejectionReason.WantedLanguageNotMatched, "Release languages ({0}) do not match any wanted language ({1})", languages, wanted);
            }

            return DownloadSpecDecision.Accept();
        }
    }
}
