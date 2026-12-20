using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.Profiles.Delay
{
    public enum DelayProfileBypass
    {
        None,
        HighestQuality,
        CustomFormatScore
    }

    public static class DelayProfileBypassExtensions
    {
        public static DelayProfileBypass GetBypass(this DelayProfile delayProfile, RemoteEpisode remoteEpisode)
        {
            if (remoteEpisode.Release.DownloadProtocol != delayProfile.PreferredProtocol)
            {
                return DelayProfileBypass.None;
            }

            var qualityProfile = remoteEpisode.Series.QualityProfile.Value;

            if (delayProfile.BypassIfHighestQuality)
            {
                var qualityComparer = new QualityModelComparer(qualityProfile);
                var bestQualityInProfile = qualityProfile.LastAllowedQuality();

                if (qualityComparer.Compare(remoteEpisode.ParsedEpisodeInfo.Quality.Quality, bestQualityInProfile) >= 0)
                {
                    return DelayProfileBypass.HighestQuality;
                }
            }

            if (delayProfile.BypassIfAboveCustomFormatScore && remoteEpisode.CustomFormatScore >= delayProfile.MinimumCustomFormatScore)
            {
                return DelayProfileBypass.CustomFormatScore;
            }

            return DelayProfileBypass.None;
        }
    }
}
