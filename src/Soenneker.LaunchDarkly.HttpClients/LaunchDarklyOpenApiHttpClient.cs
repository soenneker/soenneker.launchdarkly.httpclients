using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.LaunchDarkly.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.LaunchDarkly.HttpClients;

/// <inheritdoc cref="ILaunchDarklyOpenApiHttpClient" />
public sealed class LaunchDarklyOpenApiHttpClient : ILaunchDarklyOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private const string _cacheKeyPrefix = nameof(LaunchDarklyOpenApiHttpClient) + ":";
    private readonly string _clientId = string.Create(_cacheKeyPrefix.Length + 32, Guid.NewGuid(), static (buffer, id) =>
    {
        _cacheKeyPrefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_cacheKeyPrefix.Length..], out _, "N");
    });

    private static readonly Uri _prodBaseAddress = new("https://app.launchdarkly.com/api/v2");

    public LaunchDarklyOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(_clientId, _config, static config =>
        {
            string? baseUrl = config["LaunchDarkly:ClientBaseUrl"];
            var apiKey = config.GetStringStrict("LaunchDarkly:ApiKey");
            string authHeaderName = config["LaunchDarkly:AuthHeaderName"] ?? "Authorization";
            string? template = config["LaunchDarkly:AuthHeaderValueTemplate"];
            string authHeaderValue = template is null ? apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);

            return new HttpClientOptions
            {
                BaseAddress = baseUrl is null ? _prodBaseAddress : new Uri(baseUrl),
                DefaultRequestHeaders = new Dictionary<string, string>
                {
                    {authHeaderName, authHeaderValue},
                }
            };
        }, cancellationToken);
    }

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_clientId);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_clientId);
    }
}
