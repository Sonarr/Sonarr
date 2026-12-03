using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Tv;
using NzbDrone.SignalR;
using Sonarr.Http;
using Sonarr.Http.REST;
using Sonarr.Http.REST.Attributes;

namespace Sonarr.Api.V5.Episodes;

[V5ApiController]
public class EpisodeController : EpisodeControllerWithSignalR
{
    private readonly ILanguageSlotService _languageSlotService;
    private readonly ILanguageSlotStatusService _languageSlotStatusService;

    public EpisodeController(ISeriesService seriesService,
                         IEpisodeService episodeService,
                         IUpgradableSpecification upgradableSpecification,
                         ICustomFormatCalculationService formatCalculator,
                         ILanguageSlotService languageSlotService,
                         ILanguageSlotStatusService languageSlotStatusService,
                         IBroadcastSignalRMessage signalRBroadcaster)
        : base(episodeService, seriesService, upgradableSpecification, formatCalculator, signalRBroadcaster)
    {
        _languageSlotService = languageSlotService;
        _languageSlotStatusService = languageSlotStatusService;
    }

    [HttpGet]
    [Produces("application/json")]
    public Results<Ok<List<EpisodeResource>>, BadRequest> GetEpisodes(int? seriesId, int? seasonNumber, [FromQuery]List<int> episodeIds, int? episodeFileId, [FromQuery] EpisodeSubresource[]? includeSubresources = null)
    {
        var includeSeries = includeSubresources.Contains(EpisodeSubresource.Series);
        var includeEpisodeFile = includeSubresources.Contains(EpisodeSubresource.EpisodeFile);
        var includeImages = includeSubresources.Contains(EpisodeSubresource.Images);

        if (seriesId.HasValue)
        {
            var episodes = seasonNumber.HasValue
                ? _episodeService.GetEpisodesBySeason(seriesId.Value, seasonNumber.Value)
                : _episodeService.GetEpisodeBySeries(seriesId.Value);

            var resources = MapToResource(episodes, includeSeries, includeEpisodeFile, includeImages);
            var additionalFileIds = _languageSlotService.GetAdditionalEpisodeFileIds(seriesId.Value);
            var slotStatus = _languageSlotStatusService.GetStatus(_seriesService.GetSeries(seriesId.Value), episodes);

            foreach (var resource in resources)
            {
                resource.AdditionalEpisodeFileIds = additionalFileIds?.GetValueOrDefault(resource.Id) ?? new List<int>();
                resource.MissingLanguages = slotStatus?.GetValueOrDefault(resource.Id)?.Missing ?? new List<Language>();
            }

            return TypedResults.Ok(resources);
        }
        else if (episodeIds.Any())
        {
            return TypedResults.Ok(MapToResource(_episodeService.GetEpisodes(episodeIds), includeSeries, includeEpisodeFile, includeImages));
        }
        else if (episodeFileId.HasValue)
        {
            return TypedResults.Ok(MapToResource(_episodeService.GetEpisodesByFileId(episodeFileId.Value), includeSeries, includeEpisodeFile, includeImages));
        }

        throw new BadRequestException("seriesId or episodeIds must be provided");
    }

    [RestPutById]
    [Consumes("application/json")]
    public Ok<EpisodeResource> SetEpisodeMonitored([FromRoute] int id, [FromBody] EpisodeResource resource)
    {
        _episodeService.SetEpisodeMonitored(id, resource.Monitored);

        resource = MapToResource(_episodeService.GetEpisode(id), false, false, false);

        return TypedResults.Ok(resource);
    }

    [HttpPut("monitor")]
    [Consumes("application/json")]
    public Ok<List<EpisodeResource>> SetEpisodesMonitored([FromBody] EpisodesMonitoredResource resource, [FromQuery] EpisodeSubresource[]? includeSubresources = null)
    {
        var includeImages = includeSubresources.Contains(EpisodeSubresource.Images);

        if (resource.EpisodeIds.Count == 1)
        {
            _episodeService.SetEpisodeMonitored(resource.EpisodeIds.First(), resource.Monitored);
        }
        else
        {
            _episodeService.SetMonitored(resource.EpisodeIds, resource.Monitored);
        }

        var resources = MapToResource(_episodeService.GetEpisodes(resource.EpisodeIds), false, false, includeImages);

        return TypedResults.Ok(resources);
    }
}
