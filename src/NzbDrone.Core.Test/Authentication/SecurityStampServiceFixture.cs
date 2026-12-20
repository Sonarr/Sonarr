using System;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Authentication;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Authentication
{
    [TestFixture]
    public class SecurityStampServiceFixture : CoreTest<SecurityStampService>
    {
        private User _user;

        [SetUp]
        public void Setup()
        {
            _user = new User
            {
                Identifier = Guid.NewGuid(),
                Username = "sonarr",
                Password = "hash",
                Salt = "salt",
                Iterations = 220000
            };
        }

        [Test]
        public void should_be_valid_when_nothing_changed()
        {
            var stamp = Subject.GetSecurityStamp(_user);

            Subject.IsValid(_user, stamp).Should().BeTrue();
        }

        [Test]
        public void should_be_invalid_after_password_change()
        {
            var stamp = Subject.GetSecurityStamp(_user);

            _user.Password = "newhash";
            _user.Salt = "newsalt";

            Subject.IsValid(_user, stamp).Should().BeFalse();
        }

        [Test]
        public void should_be_invalid_after_username_change()
        {
            var stamp = Subject.GetSecurityStamp(_user);

            _user.Username = "renamed";

            Subject.IsValid(_user, stamp).Should().BeFalse();
        }

        [Test]
        public void should_be_invalid_for_a_different_user()
        {
            var stamp = Subject.GetSecurityStamp(_user);

            _user.Identifier = Guid.NewGuid();

            Subject.IsValid(_user, stamp).Should().BeFalse();
        }

        [Test]
        public void should_be_invalid_without_stamp()
        {
            Subject.IsValid(_user, null).Should().BeFalse();
        }

        [Test]
        public void should_be_invalid_without_user()
        {
            var stamp = Subject.GetSecurityStamp(_user);

            Subject.IsValid(null, stamp).Should().BeFalse();
        }
    }
}
