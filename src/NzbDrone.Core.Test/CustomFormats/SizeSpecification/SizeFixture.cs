using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.CustomFormats.SizeSpecification;

[TestFixture]
public class SizeFixture : CoreTest<Core.CustomFormats.SizeSpecification>
{
    [TestCase(2L * 1024 * 1024 * 1024, true)]
    [TestCase(1L * 1024 * 1024 * 1024, false)]
    [TestCase(5L * 1024 * 1024 * 1024, true)]
    [TestCase(6L * 1024 * 1024 * 1024, false)]
    public void should_match_size_range(long size, bool expected)
    {
        Subject.Min = 1;
        Subject.Max = 5;

        var input = new CustomFormatInput
        {
            Size = size,
        };

        Subject.IsSatisfiedBy(input).Should().Be(expected);
    }

    [Test]
    public void should_not_overflow_with_very_large_max()
    {
        Subject.Min = 0;
        Subject.Max = 10000000000000008d;

        var input = new CustomFormatInput
        {
            Size = long.MaxValue,
        };

        Subject.IsSatisfiedBy(input).Should().BeTrue();
    }
}
