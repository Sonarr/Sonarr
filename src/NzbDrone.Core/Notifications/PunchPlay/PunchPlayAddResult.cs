namespace NzbDrone.Core.Notifications.PunchPlay
{
    public class PunchPlayAddResult
    {
        public int Id { get; set; }

        // PunchPlay returns 201 for a new item and 200 (with the existing item's id) when the title, season
        // and format are already in the collection. Re-adding does not update the existing item's details.
        public bool Created { get; set; }
    }
}
