using HypnoTech.Cms.Areas.Settings.Controllers;
using Microsoft.AspNetCore.Razor.Hosting;
using Xunit;

namespace HypnoTech.Cms.UnitTests;

public sealed class SettingsViewTests
{
    [Theory]
    [InlineData("/Areas/Settings/Views/Backup/Index.cshtml")]
    [InlineData("/Areas/Settings/Views/Logs/Index.cshtml")]
    [InlineData("/Areas/Settings/Views/Logs/Details.cshtml")]
    public void Cms_assembly_includes_settings_view(string path)
    {
        var views = new RazorCompiledItemLoader().LoadItems(typeof(BackupController).Assembly);

        Assert.Contains(views, view => view.Identifier == path && view.Kind == "mvc.1.0.view");
    }
}
