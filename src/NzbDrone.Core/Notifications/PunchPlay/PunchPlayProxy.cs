using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using NLog;
using NzbDrone.Common.Cloud;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.Notifications.PunchPlay.Resource;

namespace NzbDrone.Core.Notifications.PunchPlay
{
    public interface IPunchPlayProxy
    {
        string GetUserName(string accessToken);
        HttpRequest GetOAuthRequest(string callbackUrl);
        PunchPlayAuthRefreshResource RefreshAuthToken(string refreshToken);
        PunchPlayAddResult AddToCollection(PunchPlayCollectionItemResource item, string accessToken);
        void UpdateCollectionItem(int id, PunchPlayCollectionItemUpdateResource update, string accessToken);
        void RemoveFromCollection(int id, string accessToken);
        List<PunchPlayCollectionListItemResource> GetShowCollection(string accessToken);
        int? GetTmdbIdForTvdbId(int tvdbId, string accessToken);
    }

    public class PunchPlayProxy : IPunchPlayProxy
    {
        private const string URL = "https://punchplay.tv/api/platform/v1";

        // OAuth (authorization code + PKCE) is handled by Sonarr's services, which hold the client secret.
        public const string OAuthPath = "oauth/punchplay/authorize";
        public const string RedirectUriPath = "oauth/punchplay/auth";
        public const string RenewUriPath = "oauth/punchplay/renew";

        private readonly IHttpClient _httpClient;
        private readonly IHttpRequestBuilderFactory _servicesRequestBuilder;
        private readonly Logger _logger;

        public PunchPlayProxy(IHttpClient httpClient, ISonarrCloudRequestBuilder requestBuilder, Logger logger)
        {
            _httpClient = httpClient;
            _servicesRequestBuilder = requestBuilder.Services;
            _logger = logger;
        }

        public string GetUserName(string accessToken)
        {
            var request = BuildRequest("me", HttpMethod.Get, accessToken);
            var response = _httpClient.Get<PunchPlayUserResource>(request);

            return response?.Resource?.Username ?? response?.Resource?.Name;
        }

        public HttpRequest GetOAuthRequest(string callbackUrl)
        {
            return _servicesRequestBuilder.Create()
                .Resource(OAuthPath)
                .AddQueryParam("state", callbackUrl)
                .AddQueryParam("redirect_uri", _servicesRequestBuilder.Create().Resource(RedirectUriPath).Build().Url.ToString())
                .Build();
        }

        public PunchPlayAuthRefreshResource RefreshAuthToken(string refreshToken)
        {
            var request = _servicesRequestBuilder.Create()
                .Resource(RenewUriPath)
                .AddQueryParam("refresh_token", refreshToken)
                .Build();

            return _httpClient.Get<PunchPlayAuthRefreshResource>(request)?.Resource;
        }

        public PunchPlayAddResult AddToCollection(PunchPlayCollectionItemResource item, string accessToken)
        {
            var request = BuildRequest("collection", HttpMethod.Post, accessToken);
            request.Headers.ContentType = "application/json";
            request.SetContent(item.ToJson());

            var response = MakeRequest(request);
            var resource = Json.Deserialize<PunchPlayCollectionAddResponse>(response.Content);

            return new PunchPlayAddResult
            {
                Id = resource.Id,
                Created = response.StatusCode == HttpStatusCode.Created
            };
        }

        public void UpdateCollectionItem(int id, PunchPlayCollectionItemUpdateResource update, string accessToken)
        {
            var request = BuildRequest($"collection/{id}", HttpMethod.Patch, accessToken);
            request.Headers.ContentType = "application/json";
            request.SetContent(update.ToJson());

            MakeRequest(request);
        }

        public void RemoveFromCollection(int id, string accessToken)
        {
            var request = BuildRequest($"collection/{id}", HttpMethod.Delete, accessToken);

            MakeRequest(request);
        }

        public List<PunchPlayCollectionListItemResource> GetShowCollection(string accessToken)
        {
            var items = new List<PunchPlayCollectionListItemResource>();
            string cursor = null;

            do
            {
                var builder = new HttpRequestBuilder(URL)
                    .Resource("me/collection")
                    .AddQueryParam("type", "show")
                    .AddQueryParam("status", "all")
                    .AddQueryParam("limit", 200);

                if (cursor.IsNotNullOrWhiteSpace())
                {
                    builder.AddQueryParam("cursor", cursor);
                }

                var request = PrepareRequest(builder.Build(), HttpMethod.Get, accessToken);
                var page = _httpClient.Get<PunchPlayCollectionResource>(request).Resource;

                if (page?.Items != null)
                {
                    items.AddRange(page.Items);
                }

                cursor = page?.NextCursor;
            }
            while (cursor.IsNotNullOrWhiteSpace());

            return items;
        }

        public int? GetTmdbIdForTvdbId(int tvdbId, string accessToken)
        {
            try
            {
                var request = BuildRequest($"title/show/tvdb:{tvdbId}", HttpMethod.Get, accessToken);
                var tmdbId = _httpClient.Get<PunchPlayTitleResource>(request).Resource?.Title?.TmdbId;

                return tmdbId > 0 ? tmdbId : null;
            }
            catch (HttpException ex)
            {
                _logger.Debug(ex, "Unable to find PunchPlay title for TVDB id {0}", tvdbId);
                return null;
            }
        }

        private HttpRequest BuildRequest(string resource, HttpMethod method, string accessToken)
        {
            var request = new HttpRequestBuilder(URL).Resource(resource).Build();

            return PrepareRequest(request, method, accessToken);
        }

        private static HttpRequest PrepareRequest(HttpRequest request, HttpMethod method, string accessToken)
        {
            request.RateLimit = TimeSpan.FromSeconds(2);
            request.Headers.Accept = HttpAccept.Json.Value;
            request.Method = method;

            if (accessToken.IsNotNullOrWhiteSpace())
            {
                request.Headers.Add("Authorization", "Bearer " + accessToken);
            }

            return request;
        }

        private HttpResponse MakeRequest(HttpRequest request)
        {
            try
            {
                return _httpClient.Execute(request);
            }
            catch (HttpException ex)
            {
                throw new PunchPlayException("Unable to send payload", ex);
            }
        }
    }
}
