namespace NzbDrone.Core.Notifications.PunchPlay.Resource
{
    public class PunchPlayTitleResource
    {
        public PunchPlayTitleInfoResource Title { get; set; }
    }

    public class PunchPlayTitleInfoResource
    {
        public int TmdbId { get; set; }
        public string Name { get; set; }
        public int? Year { get; set; }
    }
}
