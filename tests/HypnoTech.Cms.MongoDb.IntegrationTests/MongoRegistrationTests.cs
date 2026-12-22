using System.Collections.Generic;
using HypnoTech.Cms.Contracts.Interfaces;
using HypnoTech.Cms.MongoDb;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Media.Dal.Repositories;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Xunit;

namespace HypnoTech.Cms.MongoDb.IntegrationTests;

public sealed class MongoRegistrationTests
{
    [Fact]
    public void Legacy_regional_rates_and_tracked_order_totals_survive_a_round_trip()
    {
        HypnoTech.Ecommerce.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForEcommerce(
            new ServiceCollection(), BuildConfiguration());
        var rates = new BsonDocument { { "alone", 2m }, { "withOthers", 0.50m } };
        var order = new BsonDocument { { "tracked", true }, { "postage", 6m }, { "total", 16m } };

        var region = BsonSerializer.Deserialize<PostageRegion>(rates);
        var saved = BsonSerializer.Deserialize<Order>(order);

        Assert.Null(region.TrackingSurcharge);
        Assert.Equal(rates, region.ToBsonDocument());
        region.TrackingSurcharge = 2.25m;
        Assert.Equal(new BsonDecimal128(2.25m), region.ToBsonDocument()["trackingSurcharge"]);
        Assert.Null(saved.TrackingSurcharge);
        Assert.True(saved.Tracked);
        Assert.Equal(6m, saved.Postage);
        Assert.Equal(16m, saved.Total);
    }

    [Fact]
    public void Legacy_config_preserves_paypal_bson_without_adding_other_providers()
    {
        HypnoTech.Common.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForCommon(
            new ServiceCollection(), BuildConfiguration());
        var legacy = BsonDocument.Parse("""
            {
              "paypal": {
                "apiClientId": "example-client", "apiClientSecret": "synthetic",
                "apiUrl": null, "salesUrl": null, "paymentCompleteUrl": null,
                "paymentCancelledUrl": null, "production": true
              },
              "email": null, "mainSite": null
            }
            """);

        var config = BsonSerializer.Deserialize<Config>(legacy);

        Assert.True(config.Paypal.IsProduction);
        Assert.Equal(legacy, config.ToBsonDocument());
    }

    [Fact]
    public void Legacy_email_settings_keep_their_original_bson_when_saved()
    {
        HypnoTech.Common.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForCommon(
            new ServiceCollection(), BuildConfiguration());
        var legacy = new BsonDocument
        {
            { "enabled", true },
            { "smtpServer", "relay.example.test" },
            { "mailboxUser", "user" },
            { "mailboxPassword", "synthetic" },
            { "sender", "sender@example.test" },
            { "defaultRecipient", "recipient@example.test" }
        };

        var email = BsonSerializer.Deserialize<EmailConfig>(legacy);

        Assert.True(email.EnableEmails);
        Assert.Equal("relay.example.test", email.SmtpServer);
        Assert.Equal(25, email.SmtpPort);
        Assert.False(email.UseStartTls);
        Assert.Equal(legacy, email.ToBsonDocument());

        email.SmtpPort = 587;
        email.UseStartTls = true;
        var updated = email.ToBsonDocument();
        Assert.Equal(587, updated["smtpPort"].AsInt32);
        Assert.True(updated["useStartTls"].AsBoolean);
    }

    [Fact]
    public void Mongo_options_without_explicit_connection_string_preserve_server_and_port_fallback()
    {
        var options = new MongoOptions
        {
            Server = "legacy-mongo",
            Port = 27018
        };

        Assert.Equal("mongodb://legacy-mongo:27018", options.ConnectionString);
    }

    [Fact]
    public void Provider_registration_binds_explicit_authenticated_connection_string()
    {
        const string connectionString =
            "mongodb://synthetic-user:synthetic-password@localhost:27017/?authSource=admin";
        var configuration = BuildConfiguration(connectionString);
        var services = new ServiceCollection();

        services.UseMongoDbForCms(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<MongoOptions>>().Value;

        Assert.Equal(connectionString, options.ConnectionString);
        Assert.Equal("hypnotech_registration_tests", options.Database);
    }

    [Fact]
    public void Provider_extensions_register_representative_cms_common_ecommerce_and_media_repositories()
    {
        var configuration = BuildConfiguration();
        var services = new ServiceCollection();

        services.UseMongoDbForCms(configuration);
        HypnoTech.Common.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForCommon(services, configuration);
        HypnoTech.Ecommerce.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForEcommerce(services, configuration);
        HypnoTech.Media.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForMedia(services, configuration);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ICmsRepository<>));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ISelectListRepository));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IUserRepository));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IMerchRepository));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IAudioTrackRepository));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IVideoRepository));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IPhotoAlbumRepository));

        var registryCount = HypnoTech.Common.Models.ModelRegistry.Registrations.Count;
        var secondServices = new ServiceCollection();

        secondServices.UseMongoDbForCms(configuration);
        HypnoTech.Common.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForCommon(secondServices, configuration);
        HypnoTech.Ecommerce.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForEcommerce(secondServices, configuration);
        HypnoTech.Media.Dal.MongoDb.StartupBuilderExtensions.UseMongoDbForMedia(secondServices, configuration);

        Assert.Contains(secondServices, descriptor => descriptor.ServiceType == typeof(IUserRepository));
        Assert.Contains(secondServices, descriptor => descriptor.ServiceType == typeof(IMerchRepository));
        Assert.Contains(secondServices, descriptor => descriptor.ServiceType == typeof(IAudioTrackRepository));
        Assert.Equal(registryCount, HypnoTech.Common.Models.ModelRegistry.Registrations.Count);
        Assert.Equal(
            "username",
            BsonClassMap.LookupClassMap(typeof(HypnoTech.Common.Models.Settings.AdminUser))
                .GetMemberMap(nameof(HypnoTech.Common.Models.Settings.AdminUser.Username))
                .ElementName);
        Assert.Equal(
            "imagePath",
            BsonClassMap.LookupClassMap(typeof(HypnoTech.Ecommerce.Models.MerchItem))
                .GetMemberMap(nameof(HypnoTech.Ecommerce.Models.MerchItem.ImagePath))
                .ElementName);
        Assert.Equal(
            "related",
            BsonClassMap.LookupClassMap(typeof(HypnoTech.Media.Models.AudioTrack))
                .GetMemberMap(nameof(HypnoTech.Media.Models.AudioTrack.RelatedId))
                .ElementName);
    }

    private static IConfiguration BuildConfiguration(string connectionString = null)
    {
        var values = new Dictionary<string, string>
        {
            ["Mongo:UseMongo"] = "true",
            ["Mongo:Server"] = "localhost",
            ["Mongo:Port"] = "27017",
            ["Mongo:Database"] = "hypnotech_registration_tests",
            ["Media:AudioEnabled"] = "true",
            ["Media:YouTubeVideosEnabled"] = "true",
            ["Media:PhotoAlbumsEnabled"] = "true"
        };
        if (connectionString != null)
        {
            values["Mongo:ConnectionString"] = connectionString;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
