using System;
using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;
using Sonarr.Api.V5.Parse;

namespace NzbDrone.Api.Test.v5.Parse
{
    [TestFixture]
    public class ParsedTitleInfoResourceFixture
    {
        // Each case changes one field (or the fields behind one computed property) away from its default.
        // A dropped or swapped assignment in the mapper then leaves the resource different from the model.
        private static IEnumerable<TestCaseData> SingleFieldChanges()
        {
            yield return Case("ReleaseTitle", m => m.ReleaseTitle = "Release.Title");
            yield return Case("SeriesTitle", m => m.SeriesTitle = "Series Title");
            yield return Case("SeriesTitleInfo", m => m.SeriesTitleInfo = new SeriesTitleInfo { Title = "Series Title (2020)", TitleWithoutYear = "Series Title", Year = 2020, AllTitles = ["Series Title"] });
            yield return Case("Quality", m => m.Quality = new QualityModel(Quality.Bluray1080p));
            yield return Case("SeasonNumbers", m => m.SeasonNumbers = [1, 2]);
            yield return Case("EpisodeNumbers", m => m.EpisodeNumbers = [3, 4]);
            yield return Case("AbsoluteEpisodeNumbers", m => m.AbsoluteEpisodeNumbers = [5]);
            yield return Case("SpecialAbsoluteEpisodeNumbers", m => m.SpecialAbsoluteEpisodeNumbers = [7.5m]);
            yield return Case("AirDate", m => m.AirDate = "2026-12-07");
            yield return Case("Languages", m => m.Languages = [Language.English, Language.German]);
            yield return Case("FullSeason", m => m.FullSeason = true);
            yield return Case("IsPartialSeason", m => m.IsPartialSeason = true);
            yield return Case("IsSeasonExtra", m => m.IsSeasonExtra = true);
            yield return Case("IsSeasonTitle", m => m.IsSeasonTitle = true);
            yield return Case("IsSplitEpisode", m => m.IsSplitEpisode = true);
            yield return Case("IsMiniSeries", m => m.IsMiniSeries = true);
            yield return Case("Special", m => m.Special = true);
            yield return Case("ReleaseGroup", m => m.ReleaseGroup = "RlsGrp");
            yield return Case("ReleaseHash", m => m.ReleaseHash = "ABCDEF01");
            yield return Case("SeasonPart", m => m.SeasonPart = 2);
            yield return Case("ReleaseTokens", m => m.ReleaseTokens = ".1080p.BluRay");
            yield return Case("DailyPart", m => m.DailyPart = 3);
            yield return Case("IsPossibleSceneSeasonSpecial", m =>
            {
                m.SeasonNumbers = [1];
                m.EpisodeNumbers = [0];
            });
            yield return Case("ReleaseTypeSeasonPack", m =>
            {
                m.SeasonNumbers = [1];
                m.FullSeason = true;
            });
        }

        private static TestCaseData Case(string name, Action<ParsedEpisodeInfo> change)
        {
            return new TestCaseData(change).SetName($"should_map_{name}");
        }

        [Test]
        public void should_return_null_for_null_model()
        {
            ((ParsedEpisodeInfo)null).ToParsedTitleInfoResource().Should().BeNull();
        }

        [Test]
        public void should_map_default_model()
        {
            var model = new ParsedEpisodeInfo();

            model.ToParsedTitleInfoResource().Should().BeEquivalentTo(model);
        }

        [TestCaseSource(nameof(SingleFieldChanges))]
        public void should_map_every_property_of_the_model(Action<ParsedEpisodeInfo> change)
        {
            var model = new ParsedEpisodeInfo();
            change(model);

            model.ToParsedTitleInfoResource().Should().BeEquivalentTo(model);
        }
    }
}
