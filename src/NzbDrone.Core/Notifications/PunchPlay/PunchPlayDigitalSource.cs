using System.Runtime.Serialization;
using NzbDrone.Core.Annotations;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public enum PunchPlayDigitalSource
    {
        [FieldOption(Label = "NotificationsPunchPlaySettingsMediaPlayerSourceOther")]
        [EnumMember(Value = "other")]
        Other = 0,

        [FieldOption(Label = "Plex")]
        [EnumMember(Value = "plex")]
        Plex = 1,

        [FieldOption(Label = "Jellyfin")]
        [EnumMember(Value = "jellyfin")]
        Jellyfin = 2,

        [FieldOption(Label = "Emby")]
        [EnumMember(Value = "emby")]
        Emby = 3,
    }
}
