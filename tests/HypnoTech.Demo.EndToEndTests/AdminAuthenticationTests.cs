using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class AdminAuthenticationTests : DemoPageTest
{
    public AdminAuthenticationTests(DemoEndToEndFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public Task Admin_can_edit_and_reload_email_settings() =>
        RunJourneyAsync(
            nameof(Admin_can_edit_and_reload_email_settings),
            async page =>
            {
                await LoginAsync(page);
                await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Config");
                var port = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "SMTP Port" });
                var tls = page.GetByLabel("Use STARTTLS");
                await Assertions.Expect(port.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("25");
                await Assertions.Expect(tls).Not.ToBeCheckedAsync();

                await port.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
                await port.GetByRole(AriaRole.Textbox).FillAsync("65536");
                await port.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
                await Assertions.Expect(page.GetByText("Enter an SMTP port between 1 and 65535.")).ToBeVisibleAsync();
                await port.GetByRole(AriaRole.Textbox).FillAsync("587");
                await page.RunAndWaitForResponseAsync(
                    () => port.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync(),
                    IsConfigSave);
                await page.RunAndWaitForResponseAsync(
                    () => page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Use STARTTLS" })
                        .Locator(".slider").ClickAsync(),
                    IsConfigSave);

                var server = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "SMTP Server" });
                await server.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
                await server.GetByRole(AriaRole.Textbox).FillAsync("relay.example.test");
                await page.RunAndWaitForResponseAsync(
                    () => server.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync(),
                    IsConfigSave);

                await page.ReloadAsync();
                await Assertions.Expect(server.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("relay.example.test");
                await Assertions.Expect(port.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("587");
                await Assertions.Expect(tls).ToBeCheckedAsync();
            });

    private static bool IsConfigSave(IResponse response) =>
        response.Url.Contains("/Settings/Config/Save") && response.Ok;

    [Fact]
    public Task Protected_admin_route_requires_login_and_authenticated_user_can_log_out() =>
        RunJourneyAsync(
            nameof(Protected_admin_route_requires_login_and_authenticated_user_can_log_out),
            async page =>
            {
                await page.GotoAsync($"{Fixture.AdminUrl}/Cms/Articles");

                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Home/Login?ReturnUrl=%2FCms%2FArticles");
                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Admin Login" }))
                    .ToBeVisibleAsync();

                await page.GetByLabel("Username").FillAsync("admin");
                await page.GetByLabel("Password").FillAsync("HypnoTechDemo!2026");
                await page.GetByRole(AriaRole.Button, new() { Name = "Login", Exact = true }).ClickAsync();

                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Welcome admin" }))
                    .ToBeVisibleAsync();

                await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Backup");
                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Backup", Exact = true }))
                    .ToBeVisibleAsync();
                await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Download Site Data" }))
                    .ToBeVisibleAsync();

                await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Logs");
                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Logs", Exact = true }))
                    .ToBeVisibleAsync();
                await page.GetByRole(AriaRole.Link, new() { Name = "Logout" }).ClickAsync();

                await Assertions.Expect(page).ToHaveURLAsync($"{Fixture.AdminUrl}/Home/Login");
                await Assertions.Expect(page.GetByText("Logout Successful")).ToBeVisibleAsync();
            });
}
