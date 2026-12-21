using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Telnyx.Client.Tests;

public sealed class ClientIsolationTests
{
    [Test]
    public async Task Clients_are_reused_only_within_the_same_provider(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Telnyx:Token"] = "example";

        await using var first = new TelnyxHttpClient(cache, config, NullLogger<TelnyxHttpClient>.Instance);
        await using var second = new TelnyxHttpClient(cache, config, NullLogger<TelnyxHttpClient>.Instance);
        var client = await first.Get(cancellationToken: cancellationToken);
        if (client != await first.Get(cancellationToken: cancellationToken) || client == await second.Get(cancellationToken: cancellationToken))
            throw new InvalidOperationException("Unexpected cache sharing.");
    }
}
