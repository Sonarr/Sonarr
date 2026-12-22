using System.Collections.Generic;

namespace NzbDrone.Core.Notifications.PunchPlay.Resource
{
    public class PunchPlayCollectionResource
    {
        public List<PunchPlayCollectionListItemResource> Items { get; set; }
        public string NextCursor { get; set; }
    }

    public class PunchPlayCollectionListItemResource
    {
        public int Id { get; set; }
        public int TmdbId { get; set; }
        public string Kind { get; set; }
        public int Season { get; set; }
        public string Format { get; set; }
        public string Title { get; set; }
    }
}
