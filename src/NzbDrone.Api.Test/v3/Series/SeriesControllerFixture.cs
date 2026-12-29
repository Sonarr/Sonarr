using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Languages;
using NzbDrone.Core.SeriesStats;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;
using Sonarr.Api.V3.Series;

namespace NzbDrone.Api.Test.v3.Series
{
    [TestFixture]
    public class SeriesControllerFixture : TestBase<SeriesController>
    {
        private Core.Tv.Series _added;

        [SetUp]
        public void Setup()
        {
            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.PreferredMetadataLanguage)
                  .Returns(Language.French.Id);

            Mocker.GetMock<IAddSeriesService>()
                  .Setup(s => s.AddSeries(It.IsAny<Core.Tv.Series>()))
                  .Callback<Core.Tv.Series>(s => _added = s)
                  .Returns<Core.Tv.Series>(s => s);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.GetSeries(It.IsAny<int>()))
                  .Returns(() => _added);

            Mocker.GetMock<ISeriesStatisticsService>()
                  .Setup(s => s.SeriesStatistics(It.IsAny<int>(), It.IsAny<int>()))
                  .Returns(new SeriesStatistics());

            Mocker.GetMock<ISeriesTranslationService>()
                  .Setup(s => s.GetTranslations(It.IsAny<int>()))
                  .Returns(new List<SeriesTranslation>());
        }

        [Test]
        public void should_add_series_with_preferred_metadata_language_if_language_is_missing()
        {
            Subject.AddSeries(new SeriesResource { TvdbId = 1 });

            _added.Language.Should().Be(Language.French);
        }

        [Test]
        public void should_add_series_with_requested_language()
        {
            Subject.AddSeries(new SeriesResource { TvdbId = 1, Language = Language.Spanish });

            _added.Language.Should().Be(Language.Spanish);
        }
    }
}
