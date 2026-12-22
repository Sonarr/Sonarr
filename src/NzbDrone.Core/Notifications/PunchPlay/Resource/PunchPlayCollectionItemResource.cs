using System.Collections.Generic;

namespace NzbDrone.Core.Notifications.PunchPlay.Resource
{
    // Body for POST /collection. Null properties are not serialized.
    public class PunchPlayCollectionItemResource
    {
        public string Kind { get; set; }

        // PunchPlay's sourceId is always a TMDB id
        public int SourceId { get; set; }
        public string Title { get; set; }
        public int? Year { get; set; }
        public string Format { get; set; }
        public int? Season { get; set; }
        public bool IsAnime { get; set; }
        public string Status { get; set; }
        public string Resolution { get; set; }
        public List<string> Hdr { get; set; }
        public string Audio { get; set; }
        public string AudioChannels { get; set; }
        public string DigitalSource { get; set; }
    }
}
