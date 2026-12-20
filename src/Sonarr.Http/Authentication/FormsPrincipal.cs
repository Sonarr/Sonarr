using System.Collections.Generic;
using System.Security.Claims;
using NzbDrone.Core.Authentication;

namespace Sonarr.Http.Authentication
{
    public static class FormsPrincipal
    {
        public const string SecurityStampClaim = "stamp";

        public static ClaimsPrincipal Create(User user, string securityStamp)
        {
            var claims = new List<Claim>
            {
                new Claim("user", user.Username),
                new Claim("identifier", user.Identifier.ToString()),
                new Claim("AuthType", AuthenticationType.Forms.ToString()),
                new Claim(SecurityStampClaim, securityStamp)
            };

            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies", "user", "identifier"));
        }
    }
}
