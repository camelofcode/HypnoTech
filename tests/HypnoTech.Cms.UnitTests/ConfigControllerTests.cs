using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Cms.Areas.Settings.Controllers;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace HypnoTech.Cms.UnitTests;

public sealed class ConfigControllerTests
{
    [Fact]
    public async Task Save_preserves_smtp_settings_from_before_a_legacy_form_post()
    {
        var repository = new Settings();
        var controller = CreateController(repository);
        var form = new Config { Email = new EmailConfig { SmtpServer = "relay.example.test" } };

        Assert.IsType<OkResult>(await controller.Save(form));

        Assert.Equal("relay.example.test", repository.Saved.Email.SmtpServer);
        Assert.Equal(587, repository.Saved.Email.SmtpPort);
        Assert.True(repository.Saved.Email.UseStartTls);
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

    private static ConfigController CreateController(Settings repository) => new(repository)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private sealed class Settings : IConfigAdminRepository
    {
        public Config Saved { get; private set; }

        public Task<Config> GetConfigAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new Config { Email = new EmailConfig { SmtpPort = 587, UseStartTls = true } });

        public Task SetConfigAsync(Config config, CancellationToken cancellationToken = default)
        {
            Saved = config;
            return Task.CompletedTask;
        }
    }
}
