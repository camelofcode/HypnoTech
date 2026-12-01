using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;
using Serilog;
using Xunit;

namespace HypnoTech.Cms.MongoDb.IntegrationTests;

[Collection(MongoPersistenceContractCollection.Name)]
public sealed class MongoSerilogSinkContractTests
{
    private readonly MongoCompatibilityFixture _fixture;

    public MongoSerilogSinkContractTests(MongoCompatibilityFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Warning_sink_uses_the_configured_authenticated_connection_string()
    {
        foreach (var target in _fixture.Targets)
        {
            var databaseName = $"ht_log_{Guid.NewGuid():N}";
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["Mongo:ConnectionString"] = target.ConnectionString,
                    ["Mongo:Database"] = databaseName
                })
                .Build();
            var context = new HostBuilderContext(new Dictionary<object, object>())
            {
                Configuration = configuration
            };
            var client = new MongoClient(target.ConnectionString);

            try
            {
                var loggerConfiguration = new LoggerConfiguration();
                SerilogSinks.MongoDb(loggerConfiguration, context, "Synthetic contracts");

                using (var logger = loggerConfiguration.CreateLogger())
                {
                    logger.Warning("Synthetic authenticated sink event");
                }

                var document = await client.GetDatabase(databaseName)
                    .GetCollection<BsonDocument>("serilog")
                    .Find(Builders<BsonDocument>.Filter.Empty)
                    .SingleAsync(TestContext.Current.CancellationToken);

                Assert.Equal("Warning", document["Level"].AsString);
                Assert.Equal("Synthetic contracts", document["Properties"]["SiteName"].AsString);
            }
            catch (Exception exception)
            {
                throw new Xunit.Sdk.XunitException($"MongoDB target '{target.Name}' failed: {exception}");
            }
            finally
            {
                await client.DropDatabaseAsync(databaseName, TestContext.Current.CancellationToken);
            }
        }
    }
}
