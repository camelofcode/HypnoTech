using System.Collections.Generic;
using System.Threading.Tasks;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Xunit;

namespace HypnoTech.Cms.MongoDb.IntegrationTests;

public sealed class MongoCompatibilityFixture : IAsyncLifetime
{
    private const int MongoPort = 27017;
    private const string MongoUsername = "hypnotech_contracts";
    private const string MongoPassword = "synthetic-contract-password";

    private readonly IContainer _production = BuildContainer("mongo:4.0.3");
    private readonly IContainer _supported = BuildContainer("mongo:8.0.32-noble");
    private readonly IContainer _current = BuildContainer("mongo:9.0.8-resolute");

    public IReadOnlyList<MongoTarget> Targets =>
    [
        CreateTarget("production-4.0.3", _production),
        CreateTarget("supported-8.0.32", _supported),
        CreateTarget("current-9.0.8", _current)
    ];

    public async ValueTask InitializeAsync()
    {
        await _production.StartAsync();
        await _supported.StartAsync();
        await _current.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _current.DisposeAsync();
        await _supported.DisposeAsync();
        await _production.DisposeAsync();
    }

    private static IContainer BuildContainer(string image)
    {
        return new ContainerBuilder(image)
            .WithPortBinding(MongoPort, assignRandomHostPort: true)
            .WithEnvironment("MONGO_INITDB_ROOT_USERNAME", MongoUsername)
            .WithEnvironment("MONGO_INITDB_ROOT_PASSWORD", MongoPassword)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(MongoPort))
            .Build();
    }

    private static MongoTarget CreateTarget(string name, IContainer container)
    {
        return new MongoTarget(
            name,
            $"mongodb://{MongoUsername}:{MongoPassword}@{container.Hostname}:{container.GetMappedPublicPort(MongoPort)}/?authSource=admin");
    }
}

public sealed record MongoTarget(string Name, string ConnectionString);
