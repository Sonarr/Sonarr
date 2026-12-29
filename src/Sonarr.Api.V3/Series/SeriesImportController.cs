using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Tv;
using Sonarr.Http;

namespace Sonarr.Api.V3.Series
{
    [V3ApiController("series/import")]
    public class SeriesImportController : Controller
    {
        private readonly IAddSeriesService _addSeriesService;
        private readonly IConfigService _configService;

        public SeriesImportController(IAddSeriesService addSeriesService, IConfigService configService)
        {
            _addSeriesService = addSeriesService;
            _configService = configService;
        }

        [HttpPost]
        public object Import([FromBody] List<SeriesResource> resource)
        {
            var preferredLanguage = Language.FindById(_configService.PreferredMetadataLanguage);

            resource.ForEach(s => s.Language ??= preferredLanguage);

            var newSeries = resource.ToModel();

            return _addSeriesService.AddSeries(newSeries).ToResource();
        }
    }
}
