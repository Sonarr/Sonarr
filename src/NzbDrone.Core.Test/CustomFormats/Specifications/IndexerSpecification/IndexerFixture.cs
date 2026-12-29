using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.CustomFormats.Specifications.IndexerSpecification
{
    [TestFixture]
    public class IndexerFixture : CoreTest<Core.CustomFormats.IndexerSpecification>
    {
        private static CustomFormatInput GivenRelease(string indexer)
        {
            return new CustomFormatInput
            {
                Indexer = indexer
            };
        }

        [Test]
        public void should_match_indexer()
        {
            Subject.Value = "Nyaa";

            Subject.IsSatisfiedBy(GivenRelease("Nyaa")).Should().BeTrue();
        }

        [Test]
        public void should_not_match_different_indexer()
        {
            Subject.Value = "Nyaa";

            Subject.IsSatisfiedBy(GivenRelease("TorrentLeech")).Should().BeFalse();
        }

        [Test]
        public void should_match_case_insensitively()
        {
            Subject.Value = "nyaa";

            Subject.IsSatisfiedBy(GivenRelease("Nyaa")).Should().BeTrue();
        }

        [Test]
        public void should_be_valid()
        {
            Subject.Value = "Nyaa";

            Subject.Validate().IsValid.Should().BeTrue();
        }
    }
}
