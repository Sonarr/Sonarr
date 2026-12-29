using System.Collections.Generic;
using System.Linq;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Core.Tv.Events;

namespace NzbDrone.Core.Test.TvTests.SeriesServiceTests
{
    [TestFixture]
    public class AddSeriesFixture : CoreTest<SeriesService>
    {
        private bool _stored;

        private void GivenExpectedSeries(params Series[] series)
        {
            _stored = false;

            Mocker.GetMock<ISeriesTranslationService>()
                .Setup(s => s.AddTranslations(It.Is<List<Series>>(l => l.SequenceEqual(series))))
                .Callback(() => _stored = true);
        }

        [Test]
        public void should_store_translations_before_publishing_event()
        {
            var series = new Series { Id = 1 };

            GivenExpectedSeries(series);

            Mocker.GetMock<IEventAggregator>()
                .Setup(s => s.PublishEvent(It.IsAny<SeriesAddedEvent>()))
                .Callback(() => Assert.That(_stored, Is.True));

            Subject.AddSeries(series);

            Mocker.GetMock<IEventAggregator>()
                .Verify(s => s.PublishEvent(It.IsAny<SeriesAddedEvent>()), Times.Once());
        }

        [Test]
        public void should_store_translations_before_publishing_event_when_adding_multiple_series()
        {
            var first = new Series { Id = 1 };
            var second = new Series { Id = 2 };

            GivenExpectedSeries(first, second);

            Mocker.GetMock<IEventAggregator>()
                .Setup(s => s.PublishEvent(It.IsAny<SeriesImportedEvent>()))
                .Callback(() => Assert.That(_stored, Is.True));

            Subject.AddSeries(new List<Series> { first, second });

            Mocker.GetMock<IEventAggregator>()
                .Verify(s => s.PublishEvent(It.IsAny<SeriesImportedEvent>()), Times.Once());
        }
    }
}
