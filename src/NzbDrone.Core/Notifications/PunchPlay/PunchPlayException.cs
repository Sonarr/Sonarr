using System;
using NzbDrone.Common.Exceptions;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public class PunchPlayException : NzbDroneException
    {
        public PunchPlayException(string message)
            : base(message)
        {
        }

        public PunchPlayException(string message, Exception innerException, params object[] args)
            : base(message, innerException, args)
        {
        }
    }
}
