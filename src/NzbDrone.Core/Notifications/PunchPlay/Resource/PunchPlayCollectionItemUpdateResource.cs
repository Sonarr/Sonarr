using System.Collections.Generic;

namespace NzbDrone.Core.Notifications.PunchPlay.Resource
{
    // Body for PATCH /collection/{id}. It is a partial update, and null properties are not serialized,
    // so details Sonarr doesn't know about are left unchanged instead of being cleared.
    public class PunchPlayCollectionItemUpdateResource
    {
        public string Status { get; set; }
        public string Resolution { get; set; }
        public List<string> Hdr { get; set; }
        public string Audio { get; set; }
        public string AudioChannels { get; set; }
        public string DigitalSource { get; set; }
    }
}
