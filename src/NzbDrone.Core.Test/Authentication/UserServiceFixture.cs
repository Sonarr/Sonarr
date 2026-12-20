using System;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Authentication;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Authentication
{
    [TestFixture]
    public class UserServiceFixture : CoreTest<UserService>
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

            Mocker.GetMock<IUserRepository>()
                .Setup(c => c.SingleOrDefault())
                .Returns(() => _user);

            Mocker.GetMock<IUserRepository>()
                .Setup(c => c.Update(It.IsAny<User>()))
                .Returns<User>(u => u);

            Mocker.GetMock<IUserRepository>()
                .Setup(c => c.Insert(It.IsAny<User>()))
                .Returns<User>(u => u);
        }

        [Test]
        public void should_only_load_user_once()
        {
            Subject.FindUser();
            Subject.FindUser();

            Mocker.GetMock<IUserRepository>()
                .Verify(c => c.SingleOrDefault(), Times.Once());
        }

        [Test]
        public void should_reload_user_after_update()
        {
            Subject.FindUser();

            var updated = new User { Identifier = _user.Identifier, Username = "renamed" };
            Subject.Update(updated);
            _user = updated;

            Subject.FindUser().Username.Should().Be("renamed");
        }

        [Test]
        public void should_reload_user_after_add()
        {
            _user = null;
            Subject.FindUser().Should().BeNull();

            var added = Subject.Add("sonarr", "password");
            _user = added;

            Subject.FindUser().Should().BeSameAs(added);
        }

        [Test]
        public void should_not_change_cached_user_when_upsert_fails()
        {
            var cached = new User { Identifier = _user.Identifier, Username = "sonarr", Password = "hash", Salt = "salt" };
            _user = cached;
            Subject.FindUser();

            _user = new User { Identifier = cached.Identifier, Username = "sonarr", Password = "hash", Salt = "salt" };

            Mocker.GetMock<IUserRepository>()
                .Setup(c => c.Update(It.IsAny<User>()))
                .Throws(new InvalidOperationException());

            Assert.Throws<InvalidOperationException>(() => Subject.Upsert("sonarr", "newpassword"));

            Subject.FindUser().Password.Should().Be("hash");
        }
    }
}
