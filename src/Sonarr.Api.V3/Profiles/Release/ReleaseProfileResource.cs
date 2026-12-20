using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NzbDrone.Core.Profiles.Releases;
using Sonarr.Http.REST;

namespace Sonarr.Api.V3.Profiles.Release
{
    public class ReleaseProfileResource : RestResource
    {
        public string Name { get; set; }
        public bool Enabled { get; set; }

        // Is List<string>, string or JArray, we accept 'string' with POST for backward compatibility
        public object Required { get; set; }
        public object Ignored { get; set; }
        public bool AirDateRestriction { get; set; }
        public int AirDateGracePeriod { get; set; }
        public bool AllowSeasonPackWithoutAllEpisodesAired { get; set; }
        public int IndexerId { get; set; }
        public HashSet<int> Tags { get; set; }
        public HashSet<int> ExcludedTags { get; set; }

        public ReleaseProfileResource()
        {
            Tags = new HashSet<int>();
            ExcludedTags = new HashSet<int>();
        }
    }

    public static class RestrictionResourceMapper
    {
        public static ReleaseProfileResource ToResource(this ReleaseProfile model)
        {
            if (model == null)
            {
                return null;
            }

            return new ReleaseProfileResource
            {
                Id = model.Id,
                Name = model.Name,
                Enabled = model.Enabled,
                Required = model.Required ?? new List<string>(),
                Ignored = model.Ignored ?? new List<string>(),
                AirDateRestriction = model.AirDateRestriction,
                AirDateGracePeriod = model.AirDateGracePeriod,
                AllowSeasonPackWithoutAllEpisodesAired = model.AllowSeasonPackWithoutAllEpisodesAired,
                IndexerId = model.IndexerIds.FirstOrDefault(0),
                Tags = new HashSet<int>(model.Tags),
                ExcludedTags = new HashSet<int>(model.ExcludedTags)
            };
        }

        public static ReleaseProfile ToModel(this ReleaseProfileResource resource)
        {
            if (resource == null)
            {
                return null;
            }

            return new ReleaseProfile
            {
                Id = resource.Id,
                Name = resource.Name,
                Enabled = resource.Enabled,
                Required = resource.MapRequired(),
                Ignored = resource.MapIgnored(),
                AirDateRestriction = resource.AirDateRestriction,
                AirDateGracePeriod = resource.AirDateGracePeriod,
                AllowSeasonPackWithoutAllEpisodesAired = resource.AllowSeasonPackWithoutAllEpisodesAired,
                IndexerIds = resource.IndexerId > 0 ? new HashSet<int> { resource.IndexerId } : new HashSet<int>(),
                Tags = new HashSet<int>(resource.Tags),
                ExcludedTags = new HashSet<int>(resource.ExcludedTags)
            };
        }

        public static List<ReleaseProfileResource> ToResource(this IEnumerable<ReleaseProfile> models)
        {
            return models.Select(ToResource).ToList();
        }

        public static List<string> MapRequired(this ReleaseProfileResource profile) => ParseArray(profile.Required, "required");
        public static List<string> MapIgnored(this ReleaseProfileResource profile) => ParseArray(profile.Ignored, "ignored");

        private static List<string> ParseArray(object resource, string title)
        {
            if (resource == null)
            {
                return new List<string>();
            }

            if (resource is List<string> list)
            {
                return list;
            }

            if (resource is JsonElement array)
            {
                if (array.ValueKind == JsonValueKind.String)
                {
                    return array.GetString().Split(new[] { ',' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
                }

                if (array.ValueKind == JsonValueKind.Array)
                {
                    return array.Deserialize<List<string>>();
                }
            }

            if (resource is string str)
            {
                return str.Split(new[] { ',' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            }

            throw new BadRequestException($"Invalid field {title}, should be string or string array");
        }
    }
}
