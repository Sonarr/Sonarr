using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.TvTests.EpisodeRepositoryTests
{
    [TestFixture]
    public class EpisodesWithoutFilesFixture : DbTest<EpisodeRepository, Episode>
    {
        private Series _monitoredSeries;
        private Series _unmonitoredSeries;
        private PagingSpec<Episode> _pagingSpec;

        [SetUp]
        public void Setup()
        {
            _monitoredSeries = Builder<Series>.CreateNew()
                                        .With(s => s.Id = 0)
                                        .With(s => s.TvRageId = RandomNumber)
                                        .With(s => s.Runtime = 30)
                                        .With(s => s.Monitored = true)
                                        .With(s => s.Tags = new HashSet<int> { 10, 20 })
                                        .With(s => s.TitleSlug = "Title3")
                                        .Build();

            _unmonitoredSeries = Builder<Series>.CreateNew()
                                        .With(s => s.Id = 0)
                                        .With(s => s.TvdbId = RandomNumber)
                                        .With(s => s.Runtime = 30)
                                        .With(s => s.Monitored = false)
                                        .With(s => s.Tags = new HashSet<int> { 30 })
                                        .With(s => s.TitleSlug = "Title2")
                                        .Build();

            _monitoredSeries.Id = Db.Insert(_monitoredSeries).Id;
            _unmonitoredSeries.Id = Db.Insert(_unmonitoredSeries).Id;

            _pagingSpec = new PagingSpec<Episode>
                              {
                                  Page = 1,
                                  PageSize = 10,
                                  SortKey = "AirDate",
                                  SortDirection = SortDirection.Ascending
                              };

            var monitoredSeriesEpisodes = Builder<Episode>.CreateListOfSize(3)
                                           .All()
                                           .With(e => e.Id = 0)
                                           .With(e => e.SeriesId = _monitoredSeries.Id)
                                           .With(e => e.EpisodeFileId = 0)
                                           .With(e => e.AirDateUtc = DateTime.Now.AddDays(-5))
                                           .With(e => e.Monitored = true)
                                           .TheFirst(1)
                                           .With(e => e.Monitored = false)
                                           .TheLast(1)
                                           .With(e => e.SeasonNumber = 0)
                                           .Build();

            var unmonitoredSeriesEpisodes = Builder<Episode>.CreateListOfSize(3)
                                           .All()
                                           .With(e => e.Id = 0)
                                           .With(e => e.SeriesId = _unmonitoredSeries.Id)
                                           .With(e => e.EpisodeFileId = 0)
                                           .With(e => e.AirDateUtc = DateTime.Now.AddDays(-5))
                                           .With(e => e.Monitored = true)
                                           .TheFirst(1)
                                           .With(e => e.Monitored = false)
                                           .TheLast(1)
                                           .With(e => e.SeasonNumber = 0)
                                           .Build();

            var unairedEpisodes           = Builder<Episode>.CreateListOfSize(1)
                                           .All()
                                           .With(e => e.Id = 0)
                                           .With(e => e.SeriesId = _monitoredSeries.Id)
                                           .With(e => e.EpisodeFileId = 0)
                                           .With(e => e.AirDateUtc = DateTime.Now.AddDays(5))
                                           .With(e => e.Monitored = true)
                                           .Build();

            Db.InsertMany(monitoredSeriesEpisodes);
            Db.InsertMany(unmonitoredSeriesEpisodes);
            Db.InsertMany(unairedEpisodes);
        }

        private void GivenMonitoredFilterExpression()
        {
            _pagingSpec.FilterExpressions.Add(e => e.Monitored == true && e.Series.Monitored == true);
        }

        private void GivenUnmonitoredFilterExpression()
        {
            _pagingSpec.FilterExpressions.Add(e => e.Monitored == false || e.Series.Monitored == false);
        }

        [Test]
        public void should_get_monitored_episodes()
        {
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.Records.Should().HaveCount(1);
        }

        [Test]
        [Ignore("Specials not implemented")]
        public void should_get_episode_including_specials()
        {
            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, true);

            episodes.Records.Should().HaveCount(2);
        }

        [Test]
        public void should_not_include_unmonitored_episodes()
        {
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.Records.Should().NotContain(e => e.Monitored == false);
        }

        [Test]
        public void should_not_contain_unmonitored_series()
        {
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.Records.Should().NotContain(e => e.SeriesId == _unmonitoredSeries.Id);
        }

        [Test]
        public void should_not_return_unaired()
        {
            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.TotalRecords.Should().Be(4);
        }

        [Test]
        public void should_not_return_episodes_on_air()
        {
            var onAirEpisode = Builder<Episode>.CreateNew()
                                               .With(e => e.Id = 0)
                                               .With(e => e.SeriesId = _monitoredSeries.Id)
                                               .With(e => e.EpisodeFileId = 0)
                                               .With(e => e.AirDateUtc = DateTime.Now.AddMinutes(-15))
                                               .With(e => e.Monitored = true)
                                               .Build();

            Db.Insert(onAirEpisode);

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.TotalRecords.Should().Be(4);
            episodes.Records.Where(e => e.Id == onAirEpisode.Id).Should().BeEmpty();
        }

        [Test]
        public void should_filter_by_series_tags_when_provided()
        {
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false, new HashSet<int> { 10 });

            episodes.Records.Should().NotBeEmpty();
            episodes.Records.Should().OnlyContain(e => e.SeriesId == _monitoredSeries.Id);
        }

        [Test]
        public void should_filter_by_series_tags_with_unmonitored_series()
        {
            GivenUnmonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false, new HashSet<int> { 30 });

            episodes.Records.Should().OnlyContain(e => e.SeriesId == _unmonitoredSeries.Id);
        }

        [Test]
        public void should_match_no_series_when_tag_id_unknown()
        {
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false, new HashSet<int> { 9999 });

            episodes.Records.Should().BeEmpty();
        }

        [Test]
        public void should_ignore_empty_tag_list()
        {
            GivenMonitoredFilterExpression();

            var withFilter = Subject.EpisodesWithoutFiles(_pagingSpec, false, new HashSet<int>());
            var withNull = Subject.EpisodesWithoutFiles(_pagingSpec, false, null);

            withFilter.TotalRecords.Should().Be(withNull.TotalRecords);
        }

        private Episode GivenAiredEpisodeWithFile()
        {
            var episode = Builder<Episode>.CreateNew()
                                          .With(e => e.Id = 0)
                                          .With(e => e.SeriesId = _monitoredSeries.Id)
                                          .With(e => e.SeasonNumber = 1)
                                          .With(e => e.EpisodeFileId = 5)
                                          .With(e => e.AirDateUtc = DateTime.Now.AddDays(-5))
                                          .With(e => e.Monitored = true)
                                          .Build();

            return Db.Insert(episode);
        }

        [Test]
        public void should_not_include_episode_with_file_by_default()
        {
            GivenAiredEpisodeWithFile();
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false);

            episodes.Records.Should().HaveCount(1);
        }

        [Test]
        public void should_include_episode_with_file_that_misses_a_language_slot()
        {
            var episode = GivenAiredEpisodeWithFile();
            GivenMonitoredFilterExpression();

            var episodes = Subject.EpisodesWithoutFiles(_pagingSpec, false, null, new List<int> { episode.Id });

            episodes.Records.Should().HaveCount(2);
            episodes.Records.Should().Contain(e => e.Id == episode.Id);
            episodes.TotalRecords.Should().Be(2);
        }
    }
}
