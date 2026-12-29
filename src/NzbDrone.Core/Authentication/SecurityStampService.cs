using System;
using System.Security.Cryptography;
using System.Text;

namespace NzbDrone.Core.Authentication
{
    public interface ISecurityStampService
    {
        string GetSecurityStamp(User user);
        bool IsValid(User user, string securityStamp);
    }

    public class SecurityStampService : ISecurityStampService
    {
        public string GetSecurityStamp(User user)
        {
            var value = string.Join('\0', user.Identifier, user.Username, user.Password, user.Salt);

            return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        }

        public bool IsValid(User user, string securityStamp)
        {
            if (user == null || securityStamp == null)
            {
                return false;
            }

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(GetSecurityStamp(user)),
                Encoding.UTF8.GetBytes(securityStamp));
        }
    }
}
