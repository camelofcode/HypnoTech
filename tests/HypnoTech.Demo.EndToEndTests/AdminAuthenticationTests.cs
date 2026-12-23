using System.Buffers.Text;
using System.Security.Cryptography;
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
    public Task Collapsed_settings_tooltips_match_the_menu_labels() =>
        RunJourneyAsync(nameof(Collapsed_settings_tooltips_match_the_menu_labels), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Config");
            await page.Locator("#menu-toggle").ClickAsync();
            var links = page.Locator("#wrapper.toggled #sidebar-wrapper a");
            await Assertions.Expect(links.First).ToBeAttachedAsync();
            foreach (var link in await links.AllAsync())
            {
                await link.Locator("i").HoverAsync();
                await Assertions.Expect(page.Locator(".tooltip.show")).ToHaveTextAsync((await link.InnerTextAsync()).Trim());
            }
        });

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
    public Task Admin_can_configure_stripe_and_reveal_secrets_on_demand() =>
        RunJourneyAsync(
            nameof(Admin_can_configure_stripe_and_reveal_secrets_on_demand),
            async page =>
            {
                await LoginAsync(page);
                await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Config");
                await page.Locator("#stripe-tab").ClickAsync();
                var rows = page.Locator("#stripe tr");
                var enabled = page.GetByLabel("Enable Stripe");
                var liveMode = page.GetByLabel("Stripe live mode");
                var modeSwitch = rows.Filter(new() { HasText = "Mode" }).Locator(".slider");
                var publishable = rows.Filter(new() { HasText = "Publishable Key" });
                var secret = rows.Filter(new() { HasText = "Secret Key" });
                var webhook = rows.Filter(new() { HasText = "Webhook Signing Secret" });
                var currency = rows.Filter(new() { HasText = "Currency" });
                var countries = rows.Filter(new() { HasText = "Shipping Countries" });
                var returnUrl = rows.Filter(new() { HasText = "Return URL" });
                const string redirect = "https://shop.example.test/return?session_id={CHECKOUT_SESSION_ID}";
                await Assertions.Expect(enabled).Not.ToBeCheckedAsync();
                await Assertions.Expect(liveMode).Not.ToBeCheckedAsync();

                await EditSettingAsync(page, publishable, "pk_test_example");
                await EditSettingAsync(page, secret, "sk_test_example");
                await EditSettingAsync(page, webhook, "whsec_example");
                await EditSettingAsync(page, currency, "GBP");
                await EditSettingAsync(page, countries, "GB, IE");
                await EditSettingAsync(page, returnUrl, redirect);
                await page.RunAndWaitForResponseAsync(
                    () => rows.Filter(new() { HasText = "Enable Stripe" }).Locator(".slider").ClickAsync(),
                    IsConfigSave);
                await CheckStripeCheckoutAsync(page);
                await page.RunAndWaitForResponseAsync(() => modeSwitch.ClickAsync(), IsConfigSave);

                await page.ReloadAsync();
                await page.Locator("#stripe-tab").ClickAsync();
                await Assertions.Expect(enabled).ToBeCheckedAsync();
                await Assertions.Expect(liveMode).ToBeCheckedAsync();
                await Assertions.Expect(publishable.Locator("input")).ToHaveValueAsync("pk_test_example");
                await Assertions.Expect(currency.Locator("input")).ToHaveValueAsync("GBP");
                await Assertions.Expect(countries.Locator("input")).ToHaveValueAsync("GB, IE");
                await Assertions.Expect(returnUrl.Locator("input")).ToHaveValueAsync(redirect);
                var html = await page.ContentAsync();
                Assert.DoesNotContain("sk_test_example", html);
                Assert.DoesNotContain("whsec_example", html);
                await CheckRevealAsync(page, secret, "sk_test_example");
                await CheckRevealAsync(page, webhook, "whsec_example");
                await secret.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
                await Assertions.Expect(secret.Locator("input[type=password]")).ToHaveValueAsync("");
                await secret.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
                await Assertions.Expect(secret.Locator("input")).ToHaveValueAsync("••••••••");
                await EditSettingAsync(page, publishable, "pk_live_synthetic");
                await EditSettingAsync(page, secret, "rk_live_synthetic");
                await EditSettingAsync(page, webhook, "whsec_replacement");
                await page.RunAndWaitForResponseAsync(() => modeSwitch.ClickAsync(), IsConfigSave);
                await page.ReloadAsync();
                await page.Locator("#stripe-tab").ClickAsync();
                await Assertions.Expect(liveMode).Not.ToBeCheckedAsync();
                await Assertions.Expect(enabled).ToBeCheckedAsync();
                await Assertions.Expect(publishable.Locator("input")).ToHaveValueAsync("pk_live_synthetic");
                await CheckRevealAsync(page, secret, "rk_live_synthetic");
                await CheckRevealAsync(page, webhook, "whsec_replacement");
            });

    [Fact]
    public Task Admin_can_edit_and_reload_paypal_settings() =>
        RunJourneyAsync(
            nameof(Admin_can_edit_and_reload_paypal_settings),
            async page =>
            {
                await LoginAsync(page);
                await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Config");
                await page.Locator("#paypal-tab").ClickAsync();
                var client = page.Locator("#paypal tr").Filter(new() { HasText = "API Client Id" });
                var secret = page.Locator("#paypal tr").Filter(new() { HasText = "API Client Secret" });
                await EditSettingAsync(page, client, "example-client");
                await EditSettingAsync(page, secret, "synthetic-paypal-secret");
                await page.RunAndWaitForResponseAsync(
                    () => page.Locator("#paypal .slider").ClickAsync(), IsConfigSave);

                await page.ReloadAsync();
                await page.Locator("#paypal-tab").ClickAsync();
                await Assertions.Expect(client.GetByRole(AriaRole.Textbox)).ToHaveValueAsync("example-client");
                await Assertions.Expect(page.Locator("#paypal input[type=checkbox]")).ToBeCheckedAsync();
                Assert.DoesNotContain("synthetic-paypal-secret", await page.ContentAsync());
                await CheckRevealAsync(page, secret, "synthetic-paypal-secret");
            });

    private async Task CheckStripeCheckoutAsync(IPage admin)
    {
        var page = await admin.Context.NewPageAsync();
        try
        {
            // Both the Checkout Session response and Stripe.js stay inside the test browser.
            string request = null;
            await page.RouteAsync("**/Checkout/PayWithStripe*", async route =>
            {
                request = route.Request.PostData;
                await route.FulfillAsync(new()
                {
                    ContentType = "application/json",
                    Body = """{"status":"SUCCESS","clientSecret":"local_session","publishableKey":"pk_test_example"}"""
                });
            });
            await page.RouteAsync("https://js.stripe.com/**", route => route.FulfillAsync(new()
            {
                ContentType = "application/javascript",
                Body = """
                    window.Stripe = key => ({
                        async createEmbeddedCheckoutPage(options) {
                            if (key !== "pk_test_example" || await options.fetchClientSecret() !== "local_session") {
                                throw new Error("Incorrect checkout parameters");
                            }
                            let target;
                            return {
                                mount(selector) {
                                    target = document.querySelector(selector);
                                    target.textContent = "Local payment form";
                                },
                                destroy() { target.replaceChildren(); }
                            };
                        }
                    });
                    """
            }));
            await page.GotoAsync($"{Fixture.WebsiteUrl}/Shop");
            await page.GetByRole(AriaRole.Link, new() { Name = "Lantern House risograph", Exact = true }).ClickAsync();
            await page.GetByLabel("Choose an option").SelectOptionAsync(new SelectOptionValue { Label = "Indigo" });
            await page.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            await page.GetByTestId("persistent-basket").GetByText("Review demo checkout").ClickAsync();
            var pay = page.GetByRole(AriaRole.Button, new() { Name = "Pay with Stripe" });
            await pay.ClickAsync();
            Assert.Null(request);
            await Assertions.Expect(page.Locator(".validationMessage").First).ToBeVisibleAsync();
            await EnterDeliveryAddressAsync(page, "Synthetic Buyer");
            await page.GetByLabel("Delivery method").SelectOptionAsync(new SelectOptionValue { Index = 1 });
            await Assertions.Expect(page.Locator(".order-summary")).ToContainTextAsync("£21.50");
            await pay.ClickAsync();
            var embedded = page.Locator("#stripe-checkout");
            await Assertions.Expect(embedded).ToHaveTextAsync("Local payment form");
            var fields = System.Net.WebUtility.UrlDecode(request);
            Assert.Contains("address[name]=Synthetic Buyer", fields);
            Assert.Contains("address[countryCode]=GB", fields);
            Assert.Contains("summary[specialDelivery]=true", fields);
            Assert.Contains("__RequestVerificationToken=", fields);
            await Assertions.Expect(page.GetByLabel("Full name")).ToBeDisabledAsync();
            await page.GetByText("Back to delivery", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(embedded).ToBeEmptyAsync();
            await Assertions.Expect(page.GetByLabel("Full name")).ToHaveValueAsync("Synthetic Buyer");
            await Assertions.Expect(pay).ToBeEnabledAsync();
            await page.GetByLabel("Full name").FillAsync("Second Buyer");
            await pay.ClickAsync();
            await Assertions.Expect(embedded).ToHaveTextAsync("Local payment form");
            Assert.Contains("address[name]=Second Buyer", System.Net.WebUtility.UrlDecode(request));

            request = null;
            await page.GoBackAsync();
            await Assertions.Expect(page.GetByLabel("Choose an option")).ToBeVisibleAsync();
            await page.GoForwardAsync();
            // Chromium restores the fields silently. Other browsers can return a blank form.
            if (Fixture.BrowserName != "chromium" && await page.GetByLabel("Full name").InputValueAsync() == "")
            {
                await EnterDeliveryAddressAsync(page, "Second Buyer");
            }
            await Assertions.Expect(page.GetByLabel("Full name")).ToHaveValueAsync("Second Buyer");
            await Assertions.Expect(page.GetByLabel("Delivery country")).ToHaveValueAsync("GB");
            await Assertions.Expect(page.GetByLabel("Delivery method")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(".order-summary")).ToContainTextAsync("£21.50");
            Assert.Null(request);

            await pay.ClickAsync();
            await Assertions.Expect(embedded).ToHaveTextAsync("Local payment form");
            fields = System.Net.WebUtility.UrlDecode(request);
            Assert.Contains("address[name]=Second Buyer", fields);
            Assert.Contains("address[address1]=1 Example Street", fields);
            Assert.Contains("address[address2]=Flat 2", fields);
            Assert.Contains("address[town]=Exampleton", fields);
            Assert.Contains("address[region]=Example Region", fields);
            Assert.Contains("address[postalCode]=EX1 1EX", fields);
            Assert.Contains("address[countryCode]=GB", fields);
            Assert.Contains("summary[specialDelivery]=true", fields);
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    private static async Task EnterDeliveryAddressAsync(IPage page, string name)
    {
        await page.GetByLabel("Full name").FillAsync(name);
        await page.GetByLabel("Address line 1").FillAsync("1 Example Street");
        await page.GetByLabel("Address line 2").FillAsync("Flat 2");
        await page.GetByLabel("Town or city").FillAsync("Exampleton");
        await page.GetByLabel("County or region").FillAsync("Example Region");
        await page.GetByLabel("Postcode or ZIP").FillAsync("EX1 1EX");
        await page.GetByLabel("Delivery country").SelectOptionAsync("GB");
    }

    private static async Task CheckRevealAsync(IPage page, ILocator row, string expected)
    {
        var value = row.Locator("input");
        await Assertions.Expect(value).ToHaveValueAsync("••••••••");
        var response = await page.RunAndWaitForResponseAsync(
            () => row.GetByRole(AriaRole.Button, new() { Name = "Reveal" }).ClickAsync(),
            response => response.Url.Contains("/Settings/Config/Reveal"));
        Assert.Equal("POST", response.Request.Method);
        Assert.Contains("no-store", response.Headers["cache-control"]);
        await Assertions.Expect(value).ToHaveValueAsync(expected);
        await row.GetByRole(AriaRole.Button, new() { Name = "Hide" }).ClickAsync();
        await Assertions.Expect(value).ToHaveValueAsync("••••••••");
    }

    private static async Task EditSettingAsync(IPage page, ILocator row, string value)
    {
        await row.GetByRole(AriaRole.Button, new() { Name = "Edit" }).ClickAsync();
        await row.Locator("input").FillAsync(value);
        await page.RunAndWaitForResponseAsync(
            () => row.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync(), IsConfigSave);
    }

    private async Task AssertCmsBundleVersionsAsync(IPage page)
    {
        foreach (var path in new[] { "/_content/HypnoTech.Cms/js/script.min.js", "/_content/HypnoTech.Cms/css/style.min.css" })
        {
            var script = path.EndsWith(".js");
            var asset = page.Locator(script ? $"script[src^='{path}']" : $"link[href^='{path}']");
            var url = await asset.GetAttributeAsync(script ? "src" : "href");
            var response = await page.Context.APIRequest.GetAsync(Fixture.AdminUrl + path);
            Assert.True(response.Ok);
            var hash = Base64Url.EncodeToString(SHA256.HashData(await response.BodyAsync()));
            Assert.Equal($"{path}?v={hash}", url);
        }
    }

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

                await AssertCmsBundleVersionsAsync(page);

                await page.GetByLabel("Username").FillAsync("admin");
                await page.GetByLabel("Password").FillAsync("HypnoTechDemo!2026");
                await page.GetByRole(AriaRole.Button, new() { Name = "Login", Exact = true }).ClickAsync();

                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Welcome admin" }))
                    .ToBeVisibleAsync();

                await AssertCmsBundleVersionsAsync(page);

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
