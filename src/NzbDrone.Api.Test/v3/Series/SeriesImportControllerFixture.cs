using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;
using Sonarr.Api.V3.Series;

namespace NzbDrone.Api.Test.v3.Series
{
    [TestFixture]
    public class SeriesImportControllerFixture : TestBase<SeriesImportController>
    {
        [Test]
        public void should_only_use_preferred_metadata_language_for_series_without_language()
        {
            List<Core.Tv.Series> added = null;

            Mocker.GetMock<IConfigService>()
                  .SetupGet(s => s.PreferredMetadataLanguage)
                  .Returns(Language.French.Id);

            Mocker.GetMock<IAddSeriesService>()
                  .Setup(s => s.AddSeries(It.IsAny<List<Core.Tv.Series>>(), It.IsAny<bool>()))
                  .Callback<List<Core.Tv.Series>, bool>((s, _) => added = s)
                  .Returns<List<Core.Tv.Series>, bool>((s, _) => s);

            Subject.Import(new List<SeriesResource>
            {
                new SeriesResource { TvdbId = 1 },
                new SeriesResource { TvdbId = 2, Language = Language.Spanish }
            });

            added.Select(s => s.Language).Should().Equal(Language.French, Language.Spanish);
        }
    }
}
