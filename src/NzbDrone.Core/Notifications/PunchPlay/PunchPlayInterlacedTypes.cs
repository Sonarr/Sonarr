using System;
using System.Collections.Generic;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public static class PunchPlayInterlacedTypes
    {
        public static readonly HashSet<string> InterlacedTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "Interlaced", "MBAFF", "PAFF"
        };
    }
}
