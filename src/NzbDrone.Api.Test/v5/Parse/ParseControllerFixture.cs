using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;
using Sonarr.Api.V5.Parse;

namespace NzbDrone.Api.Test.v5.Parse
{
    [TestFixture]
    public class ParseControllerFixture : TestBase<ParseController>
    {
        // Captured from the output of ParseController.Parse before ParseResource.ParsedEpisodeInfo changed type.
        private const string MultiSeasonPackJson = """
            {
              "releaseTitle": "Series.Title.S01-S03.1080p.BluRay.x264-RlsGrp",
              "seriesTitle": "Series Title",
              "seriesTitleInfo": {
                "title": "Series Title",
                "titleWithoutYear": "Series Title",
                "year": 0
              },
              "quality": {
                "quality": {
                  "id": 7,
                  "name": "Bluray-1080p",
                  "source": "bluray",
                  "resolution": 1080
                },
                "revision": {
                  "version": 1,
                  "real": 0,
                  "isRepack": false
                }
              },
              "seasonNumbers": [
                1,
                2,
                3
              ],
              "episodeNumbers": [],
              "absoluteEpisodeNumbers": [],
              "specialAbsoluteEpisodeNumbers": [],
              "languages": [
                {
                  "id": 0,
                  "name": "Unknown"
                }
              ],
              "fullSeason": true,
              "isPartialSeason": false,
              "isMultiSeason": true,
              "isSeasonExtra": false,
              "isSeasonTitle": false,
              "isSplitEpisode": false,
              "isMiniSeries": false,
              "special": false,
              "releaseGroup": "RlsGrp",
              "releaseHash": "",
              "seasonPart": 0,
              "releaseTokens": ".1080p.BluRay.x264-RlsGrp",
              "isDaily": false,
              "isAbsoluteNumbering": false,
              "isPossibleSpecialEpisode": false,
              "isPossibleSceneSeasonSpecial": false,
              "releaseType": "multiSeasonPack"
            }
            """;

        // Captured from the output of ParseController.Parse before ParseResource.ParsedEpisodeInfo changed type.
        private const string SingleEpisodeJson = """
            {
              "releaseTitle": "Series.Title.S01E05.1080p.WEB-DL.x264-RlsGrp",
              "seriesTitle": "Series Title",
              "seriesTitleInfo": {
                "title": "Series Title",
                "titleWithoutYear": "Series Title",
                "year": 0
              },
              "quality": {
                "quality": {
                  "id": 3,
                  "name": "WEBDL-1080p",
                  "source": "web",
                  "resolution": 1080
                },
                "revision": {
                  "version": 1,
                  "real": 0,
                  "isRepack": false
                }
              },
              "seasonNumbers": [
                1
              ],
              "episodeNumbers": [
                5
              ],
              "absoluteEpisodeNumbers": [],
              "specialAbsoluteEpisodeNumbers": [],
              "languages": [
                {
                  "id": 0,
                  "name": "Unknown"
                }
              ],
              "fullSeason": false,
              "isPartialSeason": false,
              "isMultiSeason": false,
              "isSeasonExtra": false,
              "isSeasonTitle": false,
              "isSplitEpisode": false,
              "isMiniSeries": false,
              "special": false,
              "releaseGroup": "RlsGrp",
              "releaseHash": "",
              "seasonPart": 0,
              "releaseTokens": ".1080p.WEB-DL.x264-RlsGrp",
              "isDaily": false,
              "isAbsoluteNumbering": false,
              "isPossibleSpecialEpisode": false,
              "isPossibleSceneSeasonSpecial": false,
              "releaseType": "singleEpisode"
            }
            """;

        private static readonly JsonSerializerOptions IndentedOptions = new() { WriteIndented = true };

        // Serializes the whole response with STJson (as the API does), then takes the parsedEpisodeInfo
        // object out of it. JsonObject keeps the property order of the source text, and re-serializing
        // it on its own gives a fixed two-space indentation, so the text comparison pins names, order and values.
        private JsonObject GetParsedEpisodeInfoJson(string title)
        {
            var resource = Subject.Parse(title, null).Value;

            return JsonNode.Parse(STJson.ToJson(resource))["parsedEpisodeInfo"].AsObject();
        }

        // STJson and JsonNode write Environment.NewLine, and the literals take the line endings of the checkout.
        private static string Normalize(string json)
        {
            return json.ReplaceLineEndings("\n");
        }

        [Test]
        public void should_return_parsed_episode_info_for_multi_season_pack_without_matched_series()
        {
            var parsedEpisodeInfo = GetParsedEpisodeInfoJson("Series.Title.S01-S03.1080p.BluRay.x264-RlsGrp");

            Normalize(parsedEpisodeInfo.ToJsonString(IndentedOptions)).Should().Be(Normalize(MultiSeasonPackJson));

            parsedEpisodeInfo["isMultiSeason"].GetValue<bool>().Should().BeTrue();
            parsedEpisodeInfo["releaseType"].GetValue<string>().Should().Be("multiSeasonPack");
            parsedEpisodeInfo["fullSeason"].GetValue<bool>().Should().BeTrue();
            parsedEpisodeInfo["seasonNumbers"].AsArray().Select(n => n.GetValue<int>()).Should().Equal(1, 2, 3);
        }

        [Test]
        public void should_return_parsed_episode_info_for_single_episode_with_mapped_remote_episode()
        {
            Mocker.GetMock<IParsingService>()
                  .Setup(s => s.Map(It.IsAny<ParsedEpisodeInfo>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<SearchCriteriaBase>()))
                  .Returns((ParsedEpisodeInfo info, int tvdbId, int tvRageId, string imdbId, SearchCriteriaBase searchCriteria) => new RemoteEpisode
                  {
                      ParsedEpisodeInfo = info,
                      Episodes = new List<Episode>()
                  });

            var parsedEpisodeInfo = GetParsedEpisodeInfoJson("Series.Title.S01E05.1080p.WEB-DL.x264-RlsGrp");

            Normalize(parsedEpisodeInfo.ToJsonString(IndentedOptions)).Should().Be(Normalize(SingleEpisodeJson));

            parsedEpisodeInfo["releaseType"].GetValue<string>().Should().Be("singleEpisode");
            parsedEpisodeInfo["isMultiSeason"].GetValue<bool>().Should().BeFalse();
            parsedEpisodeInfo["episodeNumbers"].AsArray().Select(n => n.GetValue<int>()).Should().Equal(5);
        }
    }
}
