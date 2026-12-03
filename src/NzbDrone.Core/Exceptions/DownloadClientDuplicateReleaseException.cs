using System;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Exceptions
{
    public class DownloadClientDuplicateReleaseException : ReleaseDownloadException
    {
        public DownloadClientDuplicateReleaseException(ReleaseInfo release, string message, Exception innerException)
            : base(release, message, innerException)
        {
        }
    }
}
