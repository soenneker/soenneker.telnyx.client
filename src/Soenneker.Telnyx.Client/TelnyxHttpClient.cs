using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.HttpClients.LoggingHandler;
using Soenneker.Telnyx.Client.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Telnyx.Client;

/// <inheritdoc cref="ITelnyxHttpClient" />
public sealed class TelnyxHttpClient : ITelnyxHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelnyxHttpClient> _logger;

    private static readonly string _prefix = nameof(TelnyxHttpClient) + "-" + System.Security.Cryptography.RandomNumberGenerator.GetHexString(16, lowercase: true);
    private static long _nextId;
    private readonly string _clientId = string.Create(_prefix.Length + 16, Interlocked.Increment(ref _nextId), static (buffer, id) =>
    {
        _prefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_prefix.Length..], out _, "x16");
    });
    private static readonly Uri _prodBaseUrl = new("https://api.telnyx.com/v2/", UriKind.Absolute);

    public TelnyxHttpClient(IHttpClientCache httpClientCache, IConfiguration configuration, ILogger<TelnyxHttpClient> logger)
    {
        _httpClientCache = httpClientCache;
        _configuration = configuration;
        _logger = logger;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        // No closure: state passed explicitly + static lambda
        return _httpClientCache.Get(_clientId, (configuration: _configuration, logger: _logger), static state =>
        {
            var token = state.configuration.GetStringStrict("Telnyx:Token");
            bool logging = state.configuration.GetValue<bool>("Telnyx:RequestResponseLogging");

            List<Func<DelegatingHandler>>? handlerFactories = null;

            if (logging)
            {
                handlerFactories =
                [
                    CreateLoggingFactory(state.logger)
                ];
            }

            return new HttpClientOptions
            {
                BaseAddress = _prodBaseUrl,
                DelegatingHandlerFactories = handlerFactories,
                DefaultRequestHeaders = new System.Collections.Generic.Dictionary<string, string>
                {
                    { "Authorization", "Bearer " + token }
                }
            };
        }, cancellationToken);
    }

    private static Func<System.Net.Http.DelegatingHandler> CreateLoggingFactory(ILogger logger) =>
        () => new HttpClientLoggingHandler(logger, new HttpClientLoggingOptions
        {
            LogLevel = LogLevel.Debug,
            LogRequestBody = true,
            LogResponseBody = true,
            LogQueryString = true,
            RedactedHeaders = ["Authorization"]
        });

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_clientId);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_clientId);
    }
}
