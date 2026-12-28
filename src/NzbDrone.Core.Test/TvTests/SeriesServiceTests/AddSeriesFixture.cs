using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.Test.TvTests.SeriesServiceTests
{
    [TestFixture]
    public class AddSeriesFixture : CoreTest<SeriesService>
    {
        [Test]
        public void should_store_translations_before_publishing_event()
        {
            var translations = new List<SeriesTranslation> { new SeriesTranslation { Language = Language.English, CleanTitle = "show" } };
            var stored = false;

            Mocker.GetMock<ISeriesTranslationService>()
                .Setup(s => s.UpdateTranslations(1, translations))
                .Callback(() => stored = true);

            Mocker.GetMock<IEventAggregator>()
                .Setup(s => s.PublishEvent(It.IsAny<SeriesAddedEvent>()))
                .Callback(() => Assert.That(stored, Is.True));

            Subject.AddSeries(new Series { Id = 1, Translations = translations });

            Mocker.GetMock<IEventAggregator>()
                .Verify(s => s.PublishEvent(It.IsAny<SeriesAddedEvent>()), Times.Once());
        }
    }
}
