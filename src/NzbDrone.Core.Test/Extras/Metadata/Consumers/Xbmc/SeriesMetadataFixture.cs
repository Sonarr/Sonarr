using System.Xml.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Extras.Metadata;
using NzbDrone.Core.Extras.Metadata.Consumers.Xbmc;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.Extras.Metadata.Consumers.Xbmc
{
    [TestFixture]
    public class SeriesMetadataFixture : CoreTest<XbmcMetadata>
    {
        private Series _series;

        [SetUp]
        public void Setup()
        {
            _series = Builder<Series>.CreateNew()
                                     .With(s => s.Title = "The Series")
                                     .Build();

            Subject.Definition = new MetadataDefinition
            {
                Settings = new XbmcMetadataSettings
                {
                    SeriesMetadata = true
                }
            };
        }

        private XElement GetSeriesMetadata()
        {
            var result = Subject.SeriesMetadata(_series, SeriesMetadataReason.Scan);

            return XDocument.Parse(result.Contents).Root;
        }

        [Test]
        public void should_write_original_language_as_three_letter_code()
        {
            _series.OriginalLanguage = Language.Dutch;

            GetSeriesMetadata().Element("originallanguage").Value.Should().Be("nld");
        }

        [Test]
        public void should_not_write_original_language_if_it_has_no_iso_code()
        {
            _series.OriginalLanguage = Language.Unknown;

            GetSeriesMetadata().Element("originallanguage").Should().BeNull();
        }
    }
}
