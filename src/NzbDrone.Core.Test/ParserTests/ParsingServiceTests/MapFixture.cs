using System;
using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.DataAugmentation.Scene;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.ParserTests.ParsingServiceTests
{
    [TestFixture]
    public class MapFixture : TestBase<ParsingService>
    {
        private Series _series;
        private List<Episode> _episodes;
        private ParsedEpisodeInfo _parsedEpisodeInfo;
        private SingleEpisodeSearchCriteria _singleEpisodeSearchCriteria;

        [SetUp]
        public void Setup()
        {
            _series = Builder<Series>.CreateNew()
                .With(s => s.Title = "30 Stone")
                .With(s => s.CleanTitle = "stone")
                .With(s => s.SeasonType = SeasonType.Official)
                .Build();

            _episodes = Builder<Episode>.CreateListOfSize(1)
                                        .All()
                                        .With(e => e.AirDate = DateTime.Today.ToString(Episode.AIR_DATE_FORMAT))
                                        .Build()
                                        .ToList();

            _parsedEpisodeInfo = new ParsedEpisodeInfo
            {
                SeriesTitle = _series.Title,
                SeriesTitleInfo = new SeriesTitleInfo(),
                SeasonNumbers = [1],
                EpisodeNumbers = [1],
                Languages = [Language.English]
            };

            _singleEpisodeSearchCriteria = new SingleEpisodeSearchCriteria
            {
                Series = _series,
                EpisodeNumber = _episodes.First().EpisodeNumber,
                SeasonNumber = _episodes.First().SeasonNumber,
                Episodes = _episodes
            };

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(v => v.FindSceneMappings(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<IEnumerable<int>>()))
                  .Returns(new Dictionary<int, SceneMapping>());

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(It.IsAny<int>()))
                  .Returns(new List<Episode>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvRageId(It.IsAny<int>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByImdbId(It.IsAny<string>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTmdbId(It.IsAny<int>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>()))
                  .Returns(new List<Series>());

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle(It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new List<Series>());
        }

        private void GivenMatchBySeriesTitle()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns(new List<Series> { _series });
        }

        private void GivenMatchByTvdbId()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvdbId(It.IsAny<int>()))
                  .Returns(_series);
        }

        private void GivenMatchByTvRageId()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvRageId(It.IsAny<int>()))
                  .Returns(new List<Series> { _series });
        }

        private void GivenParseResultSeriesDoesntMatchSearchCriteria()
        {
            _parsedEpisodeInfo.SeriesTitle = "Another Name";
        }

        [Test]
        public void should_lookup_series_by_name()
        {
            GivenMatchBySeriesTitle();

            Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_use_tvdbid_when_series_title_lookup_fails()
        {
            GivenMatchByTvdbId();

            Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindByTvdbId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_use_tvrageid_when_series_title_lookup_fails()
        {
            GivenMatchByTvRageId();

            Subject.Map(_parsedEpisodeInfo, 0, _series.TvRageId, null, 0);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindByTvRageId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_not_use_tvrageid_when_scene_naming_exception_exists()
        {
            GivenMatchByTvRageId();

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(v => v.FindSceneMapping(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new SceneMapping { TvdbId = 10 });

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindByTvRageId(It.IsAny<int>()), Times.Never());

            result.Series.Should().BeNull();
        }

        [Test]
        public void should_use_search_criteria_series_title()
        {
            GivenMatchBySeriesTitle();

            Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_FindByTitle_when_search_criteria_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 10, 10, null, 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_FindByTitle_using_year_when_FindByTitle_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            _parsedEpisodeInfo.SeriesTitleInfo = new SeriesTitleInfo
            {
                Title = "Series Title 2017",
                TitleWithoutYear = "Series Title",
                Year = 2017
            };

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(_parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear, _parsedEpisodeInfo.SeriesTitleInfo.Year))
                  .Returns(new List<Series> { _series });

            Subject.Map(_parsedEpisodeInfo, 10, 10, null, 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>(), It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_FindByTvdbId_when_search_criteria_and_FindByTitle_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 10, 10, null, 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindByTvdbId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_FindByTvRageId_when_search_criteria_and_FindByTitle_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 0, 10, null, 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindByTvRageId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_not_FindByTvRageId_when_search_criteria_and_FindByTitle_matching_fails_and_tvdb_id_is_specified()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 10, 10, null, 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByTvRageId(It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_FindByImdbId_when_search_criteria_and_FindByTitle_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 0, 0, "tt12345", 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByImdbId(It.IsAny<string>()), Times.Once());
        }

        [Test]
        public void should_not_FindByImdbId_when_search_criteria_and_FindByTitle_matching_fails_and_tvdb_id_is_specified()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 10, 10, "tt12345", 0, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByImdbId(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_FindByTmdbId_when_search_criteria_and_FindByTitle_matching_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 0, 0, null, 12345, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByTmdbId(12345), Times.Once());
        }

        [Test]
        public void should_not_FindByTmdbId_when_tvdb_id_is_specified()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, 10, 0, null, 12345, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByTmdbId(It.IsAny<int>()), Times.Never());
        }

        [Test]
        public void should_match_search_criteria_series_by_tmdb_id()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            _singleEpisodeSearchCriteria.Series.TmdbId = 12345;

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, null, 12345, _singleEpisodeSearchCriteria);

            result.Series.Should().Be(_singleEpisodeSearchCriteria.Series);
            result.SeriesMatchType.Should().Be(SeriesMatchType.Id);
        }

        [Test]
        public void should_find_series_by_tmdb_id_when_title_does_not_match()
        {
            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTmdbId(12345))
                  .Returns(new List<Series> { _series });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, null, 12345);

            result.Series.Should().Be(_series);
            result.SeriesMatchType.Should().Be(SeriesMatchType.Id);
        }

        [Test]
        public void should_report_ambiguous_series_when_multiple_series_share_a_tmdb_id_and_title_does_not_match()
        {
            var series = Builder<Series>.CreateNew()
                                        .With(s => s.Id = 2)
                                        .With(s => s.CleanTitle = "seriesa")
                                        .Build();

            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 3)
                                             .With(s => s.CleanTitle = "seriesb")
                                             .Build();

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTmdbId(12345))
                  .Returns(new List<Series> { series, otherSeries });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, null, 12345);

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { series, otherSeries });
        }

        [Test]
        public void should_use_tvdbid_matching_when_alias_is_found()
        {
            Mocker.GetMock<ISceneMappingService>()
                  .Setup(s => s.FindTvdbId(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(_series.TvdbId);

            Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_use_tvrageid_match_from_search_criteria_when_title_match_fails()
        {
            GivenParseResultSeriesDoesntMatchSearchCriteria();

            Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId, _singleEpisodeSearchCriteria);

            Mocker.GetMock<ISeriesService>()
                  .Verify(v => v.FindAllByTitle(It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void should_use_scene_season_number_from_xem_mapping_if_alias_matches_a_specific_season_number()
        {
            _parsedEpisodeInfo.SeasonNumbers = [1];

            var sceneMapping = new SceneMapping
            {
                Type = "XemService",
                SceneSeasonNumber = 2
            };

            Mocker.GetMock<ISceneMappingService>()
                .Setup(s => s.FindSceneMapping(_parsedEpisodeInfo.SeriesTitle, _parsedEpisodeInfo.ReleaseTitle, _parsedEpisodeInfo.SeasonNumbers.First()))
                .Returns(sceneMapping);

            var result = Subject.Map(_parsedEpisodeInfo, _series);

            result.MappedSeasonNumber.Should().Be(sceneMapping.SceneSeasonNumber);
        }

        [Test]
        public void should_not_use_scene_season_number_from_xem_mapping_if_alias_matches_a_specific_season_number_but_did_not_parse_season_1()
        {
            _parsedEpisodeInfo.SeasonNumbers = [2];

            var sceneMapping = new SceneMapping
            {
                Type = "XemService",
                SceneSeasonNumber = 2
            };

            Mocker.GetMock<ISceneMappingService>()
                .Setup(s => s.FindSceneMapping(_parsedEpisodeInfo.SeriesTitle, _parsedEpisodeInfo.ReleaseTitle, _parsedEpisodeInfo.SeasonNumbers.First()))
                .Returns(sceneMapping);

            var result = Subject.Map(_parsedEpisodeInfo, _series);

            result.MappedSeasonNumber.Should().Be(sceneMapping.SceneSeasonNumber);
        }

        [Test]
        public void should_use_tvdbid_matching_when_alias_without_year_is_found()
        {
            var alias = "Series Alias";

            _parsedEpisodeInfo.SeriesTitle = $"{alias} {_series.Year}";
            _parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear = alias;
            _parsedEpisodeInfo.SeriesTitleInfo.Year = _series.Year;

            Mocker.GetMock<ISceneMappingService>()
                .Setup(s => s.FindTvdbId(alias, It.IsAny<string>(), It.IsAny<int>()))
                .Returns(_series.TvdbId);

            Mocker.GetMock<ISeriesService>()
                .Setup(s => s.FindByTvdbId(_series.Id))
                .Returns(_series);

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId, null);

            result.Series.Should().Be(_series);

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByTvdbId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_not_use_tvdbid_matching_when_alias_without_year_is_found_with_wrong_year()
        {
            var alias = "Series Alias";

            _parsedEpisodeInfo.SeriesTitle = $"{alias} {_series.Year}";
            _parsedEpisodeInfo.SeriesTitleInfo.TitleWithoutYear = alias;
            _parsedEpisodeInfo.SeriesTitleInfo.Year = _series.Year + 1;

            Mocker.GetMock<ISceneMappingService>()
                .Setup(s => s.FindTvdbId(alias, It.IsAny<string>(), It.IsAny<int>()))
                .Returns(_series.TvdbId);

            Mocker.GetMock<ISeriesService>()
                .Setup(s => s.FindByTvdbId(_series.Id))
                .Returns(_series);

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "", 0, null);

            result.Series.Should().BeNull();

            Mocker.GetMock<ISeriesService>()
                .Verify(v => v.FindByTvdbId(It.IsAny<int>()), Times.Once());
        }

        [Test]
        public void should_use_year_when_looking_up_by_all_titles_in_release_title()
        {
            var alias = "Series Alias";
            var title = "Series Title";

            _parsedEpisodeInfo.SeriesTitle = $"Series Title AKA Series Alias {_series.Year}";
            _parsedEpisodeInfo.SeriesTitleInfo.AllTitles = [
                title,
                alias
            ];
            _parsedEpisodeInfo.SeriesTitleInfo.Year = _series.Year;

            Mocker.GetMock<ISeriesService>()
                .Setup(s => s.FindAllByTitle(title, _series.Year))
                .Returns(new List<Series> { _series });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "", 0, null);

            result.Series.Should().Be(_series);
        }

        [Test]
        public void should_use_title_with_year_when_looking_up_by_all_titles_in_release_title()
        {
            var alias = "Series Alias";
            var title = "Series Title";

            _parsedEpisodeInfo.SeriesTitle = $"Series Title AKA Series Alias {_series.Year}";
            _parsedEpisodeInfo.SeriesTitleInfo.AllTitles = [
                title,
                alias
            ];
            _parsedEpisodeInfo.SeriesTitleInfo.Year = _series.Year;

            Mocker.GetMock<ISeriesService>()
                .Setup(s => s.FindAllByTitle($"{title} {_series.Year}"))
                .Returns(new List<Series> { _series });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "", 0, null);

            result.Series.Should().Be(_series);
        }

        [Test]
        public void should_find_series_when_only_one_of_all_titles_matches()
        {
            var title = "Series Title";

            _parsedEpisodeInfo.SeriesTitle = "Series Pinyin | Series Title | Series Alias";
            _parsedEpisodeInfo.SeriesTitleInfo.AllTitles = [
                "Series Pinyin",
                title,
                "Series Alias"
            ];

            Mocker.GetMock<ISeriesService>()
                .Setup(s => s.FindAllByTitle(title))
                .Returns(new List<Series> { _series });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "", 0, null);

            result.Series.Should().Be(_series);
        }

        [Test]
        public void should_not_have_a_mapped_season_number_when_the_scene_mapping_has_no_season()
        {
            GivenMatchBySeriesTitle();

            _parsedEpisodeInfo.SeasonNumbers = [];
            _parsedEpisodeInfo.IsSeasonTitle = true;
            _parsedEpisodeInfo.EpisodeNumbers = [];

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(v => v.FindSceneMapping(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new SceneMapping { TvdbId = _series.TvdbId });

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            result.MappedSeasonNumber.Should().BeNull();
        }

        [Test]
        public void should_ignore_scene_mapping_for_multi_season_pack_when_series_uses_non_official_season_order()
        {
            GivenMatchByTvdbId();

            _series.SeasonType = "dvd";
            _parsedEpisodeInfo.SeasonNumbers = [1, 2];
            _parsedEpisodeInfo.EpisodeNumbers = [];
            _parsedEpisodeInfo.FullSeason = true;

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(v => v.FindSceneMapping(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>()))
                  .Returns(new SceneMapping { TvdbId = _series.TvdbId, SceneSeasonNumber = 1, SeasonNumber = 3 });

            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(_series.Id))
                  .Returns([new Episode { Id = 1, SeasonNumber = 1 }, new Episode { Id = 2, SeasonNumber = 2 }, new Episode { Id = 3, SeasonNumber = 3 }]);

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            result.MappedSeasonNumber.Should().Be(1);
            result.SceneMapping.Should().BeNull();
            result.Episodes.Select(e => e.SeasonNumber).Should().Equal(1, 2);

            Mocker.GetMock<ISceneMappingService>()
                  .Verify(v => v.FindSceneMappings(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<IEnumerable<int>>()), Times.Never);
        }

        [Test]
        public void should_not_apply_xem_mapping_of_later_season_to_first_season_of_multi_season_pack()
        {
            GivenMatchByTvdbId();

            _parsedEpisodeInfo.SeasonNumbers = [1, 2];
            _parsedEpisodeInfo.EpisodeNumbers = [];
            _parsedEpisodeInfo.FullSeason = true;

            Mocker.GetMock<ISceneMappingService>()
                  .Setup(v => v.FindSceneMapping(It.IsAny<string>(), It.IsAny<string>(), 2))
                  .Returns(new SceneMapping { TvdbId = _series.TvdbId, Type = "XemService", SceneSeasonNumber = 2, SeasonNumber = 2 });

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, _series.TvRageId, _series.ImdbId, _series.TmdbId);

            result.MappedSeasonNumber.Should().Be(1);
            result.SceneMapping.Should().BeNull();
        }

        [Test]
        public void should_report_ambiguous_series_when_title_matches_multiple_series()
        {
            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 2)
                                             .Build();

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns(new List<Series> { _series, otherSeries });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, null, 0);

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { _series, otherSeries });
        }

        [Test]
        public void should_match_by_id_when_title_matches_multiple_series()
        {
            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 2)
                                             .Build();

            _series.TvdbId = 81189;

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle(It.IsAny<string>()))
                  .Returns(new List<Series> { _series, otherSeries });

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvdbId(81189))
                  .Returns(_series);

            var result = Subject.Map(_parsedEpisodeInfo, 81189, 0, null, 0);

            result.Series.Should().Be(_series);
            result.SeriesMatchType.Should().Be(SeriesMatchType.Id);
        }

        [Test]
        public void should_select_series_by_title_when_multiple_series_share_an_imdb_id()
        {
            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 2)
                                             .With(s => s.CleanTitle = "otherseries")
                                             .Build();

            _series.CleanTitle = "30stone";

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByImdbId("tt0496424"))
                  .Returns(new List<Series> { otherSeries, _series });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "tt0496424", 0);

            result.Series.Should().Be(_series);
        }

        [Test]
        public void should_report_ambiguous_series_when_multiple_series_share_an_imdb_id_and_title_does_not_match()
        {
            var series = Builder<Series>.CreateNew()
                                        .With(s => s.Id = 2)
                                        .With(s => s.CleanTitle = "seriesa")
                                        .Build();

            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 3)
                                             .With(s => s.CleanTitle = "seriesb")
                                             .Build();

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByImdbId("tt0496424"))
                  .Returns(new List<Series> { series, otherSeries });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 0, "tt0496424", 0);

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { series, otherSeries });
        }

        [Test]
        public void should_report_ambiguous_series_when_multiple_series_share_a_tvrage_id_and_title_does_not_match()
        {
            var series = Builder<Series>.CreateNew()
                                        .With(s => s.Id = 2)
                                        .With(s => s.CleanTitle = "seriesa")
                                        .Build();

            var otherSeries = Builder<Series>.CreateNew()
                                             .With(s => s.Id = 3)
                                             .With(s => s.CleanTitle = "seriesb")
                                             .Build();

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindByTvRageId(12345))
                  .Returns(new List<Series> { series, otherSeries });

            var result = Subject.Map(_parsedEpisodeInfo, 0, 12345, null, 0);

            result.Series.Should().BeNull();
            result.AmbiguousSeries.Should().BeEquivalentTo(new[] { series, otherSeries });
        }

        [Test]
        public void should_match_search_criteria_by_english_title_before_tvdbid()
        {
            _parsedEpisodeInfo.SeriesTitle = "English Title";

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle("English Title"))
                  .Returns([_series]);

            var result = Subject.Map(_parsedEpisodeInfo, _series.TvdbId, 0, null, 0, _singleEpisodeSearchCriteria);

            result.Series.Should().Be(_series);
            result.SeriesMatchType.Should().Be(SeriesMatchType.Title);
        }

        [Test]
        public void should_not_match_search_criteria_by_english_title_when_it_is_the_title_of_another_series()
        {
            var otherSeries = new Series { Id = 100, TvdbId = 100, CleanTitle = "englishtitle", SeasonType = SeasonType.Official };

            _parsedEpisodeInfo.SeriesTitle = "English Title";

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByEnglishTitle("English Title"))
                  .Returns([_series]);

            Mocker.GetMock<ISeriesService>()
                  .Setup(s => s.FindAllByTitle("English Title"))
                  .Returns([otherSeries]);

            Subject.Map(_parsedEpisodeInfo, 0, 0, null, 0, _singleEpisodeSearchCriteria).Series.Should().Be(otherSeries);
        }
    }
}
