using System;
using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public class PunchPlaySettingsValidator : AbstractValidator<PunchPlaySettings>
    {
        public PunchPlaySettingsValidator()
        {
            RuleFor(c => c.AccessToken).NotEmpty();
            RuleFor(c => c.RefreshToken).NotEmpty();
            RuleFor(c => c.Expires).NotEmpty();
        }
    }

    public class PunchPlaySettings : NotificationSettingsBase<PunchPlaySettings>
    {
        private static readonly PunchPlaySettingsValidator Validator = new();

        public PunchPlaySettings()
        {
            SignIn = "startOAuth";
            DigitalSource = (int)PunchPlayDigitalSource.Plex;
        }

        [FieldDefinition(0, Label = "NotificationsPunchPlaySettingsAccessToken", Type = FieldType.Textbox, Hidden = HiddenType.Hidden)]
        public string AccessToken { get; set; }

        [FieldDefinition(1, Label = "NotificationsPunchPlaySettingsRefreshToken", Type = FieldType.Textbox, Hidden = HiddenType.Hidden)]
        public string RefreshToken { get; set; }

        [FieldDefinition(2, Label = "NotificationsPunchPlaySettingsExpires", Type = FieldType.Textbox, Hidden = HiddenType.Hidden)]
        public DateTime Expires { get; set; }

        [FieldDefinition(3, Label = "NotificationsPunchPlaySettingsAuthUser", Type = FieldType.Textbox, Hidden = HiddenType.Hidden)]
        public string AuthUser { get; set; }

        [FieldDefinition(4, Label = "NotificationsPunchPlaySettingsMediaPlayerSource", Type = FieldType.Select, SelectOptions = typeof(PunchPlayDigitalSource), HelpText = "NotificationsPunchPlaySettingsMediaPlayerSourceHelpText")]
        public int DigitalSource { get; set; }

        [FieldDefinition(5, Label = "NotificationsPunchPlaySettingsAuthenticateWithPunchPlay", Type = FieldType.OAuth)]
        public string SignIn { get; set; }

        public override NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }
}
