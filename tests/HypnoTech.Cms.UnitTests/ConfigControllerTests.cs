using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Cms.Areas.Settings.Controllers;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HypnoTech.Cms.UnitTests;

public sealed class ConfigControllerTests
{
    [Theory]
    [InlineData("{}", false, false)]
    [InlineData("""{ "Enabled": true }""", true, false)]
    [InlineData("""{ "Enabled": true, "Providers": [] }""", false, false)]
    [InlineData("""{ "Enabled": true, "Providers": ["PayPal"] }""", true, false)]
    [InlineData("""{ "Enabled": true, "Providers": ["stripe"] }""", false, true)]
    [InlineData("""{ "Enabled": true, "Providers": ["Paypal", "Stripe"] }""", true, true)]
    [InlineData("""{ "Enabled": false, "Providers": ["Paypal", "Stripe"] }""", false, false)]
    public async Task Index_includes_only_configured_provider_tabs(string ecommerce, bool paypal, bool stripe)
    {
        using var json = new MemoryStream(Encoding.UTF8.GetBytes($$"""{ "Ecommerce": {{ecommerce}} }"""));
        var configuration = new ConfigurationBuilder().AddJsonStream(json).Build();
        var controller = CreateController(new Settings(), configuration);

        var result = Assert.IsType<ViewResult>(await controller.Index());
        var model = Assert.IsType<Config>(result.Model);

        Assert.Equal(paypal, model.Paypal != null);
        Assert.Equal(stripe, model.Stripe != null);
        Assert.False(model.Stripe?.Enabled ?? false);
        Assert.False(model.Stripe?.IsProduction ?? false);
    }

    [Fact]
    public async Task Save_stripe_keeps_hidden_paypal_and_unedited_sections()
    {
        var repository = new Settings();
        repository.Current.Paypal = new PaypalConfig { ApiClientId = "original" };
        var controller = CreateController(repository, new ConfigurationManager
        {
            ["Ecommerce:Enabled"] = "true",
            ["Ecommerce:Providers:0"] = "Stripe"
        });

        var form = new Config
        {
            Paypal = new PaypalConfig { ApiClientId = "hidden" },
            Stripe = new StripeConfig { Enabled = true, IsProduction = true, SecretKey = "rk_live_synthetic" }
        };
        Assert.IsType<OkResult>(await controller.Save(form));

        Assert.Equal("original", repository.Saved.Paypal.ApiClientId);
        Assert.True(repository.Saved.Stripe.Enabled);
        Assert.True(repository.Saved.Stripe.IsProduction);
        Assert.Equal("rk_live_synthetic", repository.Saved.Stripe.SecretKey);
        Assert.Equal(587, repository.Saved.Email.SmtpPort);
    }

    [Fact]
    public async Task Save_switching_stripe_mode_keeps_the_saved_secrets()
    {
        var repository = new Settings();
        repository.Current.Stripe = new StripeConfig
        {
            SecretKey = "sk_test_synthetic",
            WebhookSecret = "whsec_synthetic_test"
        };
        var controller = CreateController(repository, new ConfigurationManager
        {
            ["Ecommerce:Enabled"] = "true",
            ["Ecommerce:Providers:0"] = "Stripe"
        });

        foreach (var live in new[] { true, false })
        {
            var form = new Config { Stripe = new StripeConfig { IsProduction = live } };
            Assert.IsType<OkResult>(await controller.Save(form));

            var saved = repository.Saved.Stripe;
            Assert.Equal(live, saved.IsProduction);
            Assert.Equal("sk_test_synthetic", saved.SecretKey);
            Assert.Equal("whsec_synthetic_test", saved.WebhookSecret);
        }
    }

    [Fact]
    public void Config_json_omits_payment_secrets_from_the_page_and_cms_export()
    {
        var config = new Config
        {
            Paypal = new PaypalConfig { ApiClientId = "example-client", ApiClientSecret = "private-paypal" },
            Stripe = new StripeConfig
            {
                PublishableKey = "pk_test_example",
                SecretKey = "sk_test_private",
                WebhookSecret = "whsec_private_test"
            }
        };

        var page = JsonSerializer.Serialize(config, JsonSerializerOptions.Web);
        var backup = Newtonsoft.Json.JsonConvert.SerializeObject(config);
        foreach (var json in new[] { page, backup })
        {
            Assert.DoesNotContain("private", json);
            Assert.Contains("example-client", json);
            Assert.Contains("pk_test_example", json);
        }
    }

    [Fact]
    public async Task Reveal_returns_only_the_requested_secret_for_an_enabled_provider()
    {
        var repository = new Settings();
        repository.Current.Paypal = new PaypalConfig { ApiClientSecret = "synthetic-paypal" };
        repository.Current.Stripe = new StripeConfig
        {
            SecretKey = "sk_test_synthetic",
            WebhookSecret = "whsec_synthetic_test"
        };
        var configuration = new ConfigurationManager
        {
            ["Ecommerce:Enabled"] = "true",
            ["Ecommerce:Providers:0"] = "Stripe"
        };
        var controller = CreateController(repository, configuration);

        Assert.IsType<BadRequestResult>(await controller.Reveal("paypal_apiClientSecret"));
        Assert.IsType<BadRequestResult>(await controller.Reveal("email_mailboxPassword"));
        var result = Assert.IsType<JsonResult>(await controller.Reveal("stripe_secretKey"));
        Assert.Equal("""{"value":"sk_test_synthetic"}""", JsonSerializer.Serialize(result.Value));

        result = Assert.IsType<JsonResult>(await controller.Reveal("stripe_webhookSecret"));
        Assert.Equal("""{"value":"whsec_synthetic_test"}""", JsonSerializer.Serialize(result.Value));
        configuration["Ecommerce:Enabled"] = "false";
        Assert.IsType<BadRequestResult>(await controller.Reveal("stripe_secretKey"));
        Assert.IsType<BadRequestResult>(await controller.Reveal("stripe_webhookSecret"));
    }

    [Fact]
    public async Task Save_keeps_the_submitted_paypal_settings_and_propagates_request_cancellation()
    {
        var repository = new Settings();
        var controller = CreateController(repository);
        using var request = new CancellationTokenSource();
        controller.HttpContext.RequestAborted = request.Token;
        var form = new Config
        {
            Paypal = new PaypalConfig { ApiClientId = "example-client", IsProduction = true }
        };

        Assert.IsType<OkResult>(await controller.Save(form));

        Assert.Equal("example-client", repository.Saved.Paypal.ApiClientId);
        Assert.True(repository.Saved.Paypal.IsProduction);
        Assert.Equal(request.Token, repository.ReadToken);
        Assert.Equal(request.Token, repository.WriteToken);
    }

    [Fact]
    public async Task Save_uses_submitted_email_settings_without_restoring_previous_port_or_tls()
    {
        var repository = new Settings();
        var controller = CreateController(repository);
        var form = new Config { Email = new EmailConfig { SmtpServer = "relay.example.test" } };

        Assert.IsType<OkResult>(await controller.Save(form));

        Assert.Equal("relay.example.test", repository.Saved.Email.SmtpServer);
        Assert.Equal(25, repository.Saved.Email.SmtpPort);
        Assert.False(repository.Saved.Email.UseStartTls);
    }

    [Fact]
    public async Task Save_rejects_invalid_model_binding_without_replacing_config()
    {
        var repository = new Settings();
        var controller = CreateController(repository);
        controller.ModelState.AddModelError("config.email.smtpPort", "Invalid port");

        Assert.IsType<BadRequestResult>(await controller.Save(new Config()));
        Assert.Null(repository.Saved);
    }

    private static ConfigController CreateController(Settings repository, IConfiguration configuration = null) =>
        new(repository, configuration ?? new ConfigurationManager { ["Ecommerce:Enabled"] = "true" })
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private sealed class Settings : IConfigAdminRepository
    {
        public Config Current { get; } = new() { Email = new EmailConfig { SmtpPort = 587, UseStartTls = true } };
        public Config Saved { get; private set; }
        public CancellationToken ReadToken { get; private set; }
        public CancellationToken WriteToken { get; private set; }

        public Task<Config> GetConfigAsync(CancellationToken cancellationToken = default)
        {
            ReadToken = cancellationToken;
            return Task.FromResult(Current);
        }

        public Task SetConfigAsync(Config config, CancellationToken cancellationToken = default)
        {
            Saved = config;
            WriteToken = cancellationToken;
            return Task.CompletedTask;
        }
    }
}
