using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using HtmlAgilityPack;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Services;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using Stripe;
using File = System.IO.File;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class StripeCheckoutTests(DemoMongoFixture mongo) : IClassFixture<DemoMongoFixture>
{
    private const string SigningSecret = "whsec_synthetic";
    private const string SessionId = "cs_test_checkout";

    private static StripeConfig Settings() => new()
    {
        Enabled = true,
        Currency = "GBP",
        AllowedShippingCountries = "GB, FR",
        WebhookSecret = SigningSecret,
        SecretKey = "sk_test_local",
        PublishableKey = "pk_test_local"
    };

    [Theory]
    [InlineData(false, 1400, 3575, null, PromotionType.Sale)]
    [InlineData(true, 1120, 3015, null, PromotionType.Sale)]
    [InlineData(true, 1120, 3015, "PRINT20", PromotionType.MoneyOff)]
    [InlineData(true, 1400, 2175, "PAIR", PromotionType.BuyXGetY)]
    [InlineData(true, 1400, 3125, "POSTAGE", PromotionType.FreeDelivery)]
    [InlineData(true, 1400, 2800, "POSTAGE", PromotionType.FreeDelivery, false)]
    public async Task Sandbox_checkout_saves_priced_order_and_fulfils_only_after_a_signed_paid_event(
        bool saleEnabled, int unitPence, int totalPence, string code, PromotionType type, bool tracked = true)
    {
        var token = TestContext.Current.CancellationToken;
        var root = Directory.CreateTempSubdirectory("lantern-checkout-").FullName;
        var previousDirectory = Directory.GetCurrentDirectory();
        var dbName = $"checkout_{Guid.NewGuid():N}";
        var db = new MongoClient($"mongodb://{mongo.Host}:{mongo.Port}").GetDatabase(dbName);
        var requests = new ConcurrentQueue<(string Auth, string Key, IFormCollection Form)>();
        var rejectSession = false;
        var firstSession = false;
        var rejectExpiry = false;
        var sessionStatus = "open";
        var intentStatus = "requires_payment_method";
        var sessionCalls = new ConcurrentQueue<string>();
        await using var paypal = await PayPalServiceTests.PayPalApiStub.StartAsync();
        await using var api = await StartApiAsync(async context =>
        {
            if (rejectSession)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new { error = new { message = "Unavailable" } }, context.RequestAborted);
                return;
            }
            requests.Enqueue((context.Request.Headers.Authorization, context.Request.Headers["Idempotency-Key"],
                await context.Request.ReadFormAsync(context.RequestAborted)));
            await context.Response.WriteAsJsonAsync(new
            {
                id = firstSession ? "cs_test_previous" : SessionId,
                @object = "checkout.session",
                amount_total = totalPence,
                currency = "gbp",
                created = 1780000000,
                client_secret = firstSession ? "cs_test_previous_secret" : "cs_test_checkout_secret_example"
            }, context.RequestAborted);
        }, async context =>
        {
            sessionCalls.Enqueue(context.Request.Method);
            var expire = HttpMethods.IsPost(context.Request.Method);
            if (expire && rejectExpiry)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new { error = new { message = "Cannot expire" } }, context.RequestAborted);
                return;
            }
            await context.Response.WriteAsJsonAsync(new
            {
                id = "cs_test_previous",
                @object = "checkout.session",
                mode = "payment",
                status = expire ? "expired" : sessionStatus,
                payment_status = "unpaid",
                payment_intent = context.Request.Query.Any(p => p.Key.StartsWith("expand") && p.Value.Contains("payment_intent"))
                    ? new { id = "pi_previous", @object = "payment_intent", status = intentStatus } : null,
                amount_total = totalPence,
                currency = "gbp",
                client_secret = "cs_test_previous_secret"
            }, context.RequestAborted);
        });

        try
        {
            HypnoTech.Cms.FormClassMapping.Maps.Clear();
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            string[] args =
            [
                $"--Mongo:Server={mongo.Host}", $"--Mongo:Port={mongo.Port}", $"--Mongo:Database={dbName}",
                $"--UploadPath={root}/uploads", "--Demo:SeedOnStartup=true", "--urls=http://127.0.0.1:0"
            ];
            using var admin = Admin.Program.CreateHostBuilder(args)
                .ConfigureWebHost(web => web.UseContentRoot(AppContext.BaseDirectory).UseEnvironment(Environments.Development))
                .Build();
            await admin.StartAsync(token);
            await admin.StopAsync(token);

            var site = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../examples/HypnoTech.Demo.Website"));
            Directory.CreateDirectory(Path.Combine(root, "EmailTemplates"));
            foreach (var template in Directory.GetFiles(Path.Combine(site, "EmailTemplates"), "*.hbs"))
            {
                File.Copy(template, Path.Combine(root, "EmailTemplates", Path.GetFileName(template)));
            }
            Directory.SetCurrentDirectory(root);
            using var host = Website.Program.CreateHostBuilder(args)
                .ConfigureWebHost(web => web.UseContentRoot(site).UseEnvironment(Environments.Development)
                    .ConfigureServices(services => services
                        .AddTransient<IPayPalService>(_ => PayPalServiceTests.CreateService(paypal.BaseUrl))
                        .AddTransient<IStripeService>(provider =>
                        new LocalStripe(provider.GetRequiredService<IOrderRepository>(),
                            provider.GetRequiredService<IConfiguration>(), BaseUrl(api)))))
                .Build();
            await host.StartAsync(token);
            using var scope = host.Services.CreateScope();
            Assert.IsType<LocalStripe>(scope.ServiceProvider.GetRequiredService<IStripeService>());
            var configs = scope.ServiceProvider.GetRequiredService<IConfigAdminRepository>();
            var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var codes = scope.ServiceProvider.GetRequiredService<IDownloadCodeRepository>();
            var collection = new DownloadCodeCollection
            {
                Name = "Demo",
                RedemptionUrl = "https://example.test",
                Codes = [new() { Code = "SYNTHETIC-1" }, new() { Code = "SYNTHETIC-2" }]
            };
            await codes.AddCodeCollectionAsync(collection, token);
            await db.GetCollection<BsonDocument>("merches").UpdateOneAsync(
                new BsonDocument("slug", "lantern-house-risograph"),
                Builders<BsonDocument>.Update.Set("downloadCodeId", collection.Id), cancellationToken: token);
            var config = await configs.GetConfigAsync(token);
            config.Stripe = Settings();
            await configs.SetConfigAsync(config, token);

            using var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = new Uri(BaseUrl(host).Replace("127.0.0.1", "localhost")) };
            using var checkout = await client.GetAsync("/Checkout", token);
            var html = await checkout.Content.ReadAsStringAsync(token);
            // Loopback test Kestrel uses HTTP, while the front end marks antiforgery cookies Secure.
            var antiforgery = checkout.Headers.GetValues("Set-Cookie")
                .Single(cookie => cookie.Contains("Antiforgery")).Split(';')[0];
            client.DefaultRequestHeaders.Add("Cookie", antiforgery);
            void UsePendingSession(HttpResponseMessage result)
            {
                var cookie = result.Headers.GetValues("Set-Cookie")
                    .Single(value => value.StartsWith("stripe_checkout="));
                Assert.Contains("httponly", cookie.ToLowerInvariant());
                Assert.DoesNotContain("cs_test_", cookie);
                client.DefaultRequestHeaders.Remove("Cookie");
                client.DefaultRequestHeaders.Add("Cookie", $"{antiforgery}; {cookie.Split(';')[0]}");
            }

            Assert.Contains("Pay with Stripe", html);
            Assert.DoesNotContain("Pay with PayPal", html);
            Assert.DoesNotContain("sk_test_", html);
            Assert.DoesNotContain(SigningSecret, html);
            var page = new HtmlDocument();
            page.LoadHtml(html);
            var form = new Dictionary<string, string>
            {
                ["summary.countryCode"] = "GB",
                ["summary.specialDelivery"] = "true",
                ["summary.items[0].merchId"] = "64b700000000000000000001",
                ["summary.items[0].optionId"] = "64b710000000000000000002",
                ["summary.items[1].merchId"] = "64b700000000000000000001",
                ["summary.items[1].optionId"] = "64b710000000000000000002",
                ["summary.total"] = "0.01",
                ["address.name"] = "Test Buyer",
                ["address.address1"] = "1 Test Street",
                ["address.town"] = "Test Town",
                ["address.region"] = "Testshire",
                ["address.countryCode"] = "GB",
                ["address.postalCode"] = "EX1 1EX"
            };
            Task<HttpResponseMessage> PayAsync() =>
                client.PostAsync("/Checkout/PayWithStripe", new FormUrlEncodedContent(form), token);
            Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync()).StatusCode);
            form["__RequestVerificationToken"] = page.DocumentNode
                .SelectSingleNode("//input[@name='__RequestVerificationToken']").GetAttributeValue("value", "");
            form["address.countryCode"] = "US";
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            form["summary.countryCode"] = "US";
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            form["address.countryCode"] = form["summary.countryCode"] = "GB";
            form["summary.items[0].optionId"] = "missing";
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            form["summary.items[0].optionId"] = form["summary.items[1].optionId"];
            config.Stripe.Currency = "JPY";
            await configs.SetConfigAsync(config, token);
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            config.Stripe.Currency = "GBP";
            config.Stripe.IsProduction = true;
            config.Stripe.PublishableKey = "pk_live_synthetic";
            config.Stripe.SecretKey = "sk_live_synthetic";
            await configs.SetConfigAsync(config, token);
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            Assert.DoesNotContain("Pay with Stripe", await client.GetStringAsync("/Checkout", token));
            Assert.Empty(requests);

            config.Paypal = new PaypalConfig
            {
                ApiClientId = "example",
                ApiClientSecret = "test",
                PaymentCompleteUrl = "https://example.test/complete",
                PaymentCancelledUrl = "https://example.test/cancel"
            };
            await configs.SetConfigAsync(config, token);
            Assert.Contains("Pay with PayPal", await client.GetStringAsync("/Checkout", token));
            config.Stripe = Settings();
            await configs.SetConfigAsync(config, token);
            var both = await client.GetStringAsync("/Checkout", token);
            Assert.Contains("Pay with PayPal", both);
            Assert.Contains("Pay with Stripe", both);
            var profiles = scope.ServiceProvider.GetRequiredService<IPostageProfileRepository>();
            var profile = await profiles.GetProfileAsync("Small parcel", token);
            profile.UnitedKingdom.TrackingSurcharge = null;
            await profiles.UpdateProfileAsync(profile, token);
            Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
            Assert.Empty(requests);

            profile.UnitedKingdom.TrackingSurcharge = 3.25m;
            await profiles.UpdateProfileAsync(profile, token);
            var promotions = scope.ServiceProvider.GetRequiredService<IPromotionRepository>();
            var pair = type == PromotionType.BuyXGetY;
            var total = totalPence / 100m;
            var delivery = type == PromotionType.FreeDelivery;
            form["summary.specialDelivery"] = tracked.ToString();
            var surcharge = tracked ? 3.25m : 0m;
            var postage = (delivery ? 0m : 4.50m) + surcharge;
            var discount = 28m + postage - total;
            var sale = new Promotion
            {
                Name = "Prints sale",
                Enabled = saleEnabled,
                DiscountAmount = pair ? 100m : 20m,
                MinimumSpend = delivery ? 28m : 0m,
                Code = code,
                MaximumTotalUses = pair ? 1 : code == null ? null : 2,
                Type = type,
                QualifyingProducts = [new() { Category = "Shop", SubCategory = "Prints" }],
                RewardProducts = pair ? [new() { Category = "Shop", SubCategory = "Prints" }] : []
            };
            Assert.Null(await promotions.SavePromotionAsync(sale, token));
            async Task CheckUsesAsync(int reserved, int redeemed)
            {
                var offer = Assert.Single(await promotions.GetPromotionsAsync(token));
                Assert.Equal(reserved, offer.ReservedUses);
                Assert.Equal(redeemed, offer.RedeemedUses);
            }
            var service = scope.ServiceProvider.GetRequiredService<ICheckoutService>();
            if (saleEnabled)
            {
                if (code != null)
                {
                    Assert.DoesNotContain(code, await client.GetStringAsync("/Shop", token));
                    form["summary.promotionCode"] = $" {code.ToLowerInvariant()} ";
                }
                form["summary.expectedTotal"] = tracked ? "35.75" : "32.50";
                foreach (var path in new[] { "/Checkout/Pay", "/Checkout/PayWithStripe" })
                {
                    var stale = await client.PostAsync(path, new FormUrlEncodedContent(form), token);
                    Assert.Contains("total has changed", await stale.Content.ReadAsStringAsync(token));
                }
                Assert.Empty(requests);
                Assert.Empty(paypal.RequestPaths);
                form["summary.expectedTotal"] = total.ToString("F2");
                async Task<string> StartPayPalAsync()
                {
                    using var payment = await client.PostAsync("/Checkout/Pay", new FormUrlEncodedContent(form), token);
                    return await payment.Content.ReadAsStringAsync(token);
                }
                if (pair)
                {
                    var attempts = await Task.WhenAll(StartPayPalAsync(), StartPayPalAsync());
                    Assert.Single(attempts, body => body.Contains("SUCCESS"));
                    Assert.Contains("review your updated basket", Assert.Single(attempts, body => body.Contains("INVALID")));
                    Assert.Single(paypal.RequestPaths, path => path == "/v1/payments/payment");
                }
                else
                {
                    Assert.Contains("SUCCESS", await StartPayPalAsync());
                }
                Assert.Contains($"\"price\":\"{unitPence / 100m:F2}\"", paypal.CreateRequestBody);
                Assert.Contains($"\"total\":\"{total:F2}\"", paypal.CreateRequestBody);
                if (pair)
                {
                    Assert.Contains("\"price\":\"0.00\"", paypal.CreateRequestBody);
                }
                var paypalOrder = await orders.GetOrderAsync("PAY-SYNTHETIC", token);
                Assert.Equal(total, paypalOrder.Total);
                Assert.Equal(discount, paypalOrder.Discount);
                Assert.Equal(code, paypalOrder.PromotionCode);
                Assert.Equal(pair ? 2 : 1, paypalOrder.Items.Count);
                Assert.All(paypalOrder.Items, item => Assert.Equal(delivery ? null : sale.Id, item.PromotionId));
                Assert.Equal(postage, paypalOrder.Postage);
                if (delivery)
                {
                    Assert.Contains($"\"shipping\":\"{postage:F2}\"", paypal.CreateRequestBody);
                    Assert.Equal(4.50m, paypalOrder.DeliveryDiscount.Amount);
                    Assert.Equal(sale.Id, paypalOrder.DeliveryDiscount.PromotionId);
                }
                Assert.Contains(paypalOrder.Items, item => item.RowPrice == unitPence / 100m);
                if (pair)
                {
                    Assert.Contains(paypalOrder.Items, item => item.RowPrice == 0m);
                    await CheckUsesAsync(1, 0);
                    Assert.Contains("total has changed", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    Assert.Empty(requests);
                    await service.CancelAsync(paypalOrder.PaymentId, token);
                    await CheckUsesAsync(0, 0);
                    Assert.Equal("INVALID", (await service.CompleteAsync(paypalOrder.PaymentId, "payer", token)).Status);
                    Assert.DoesNotContain("/v1/payments/payment/PAY-SYNTHETIC/execute", paypal.RequestPaths);
                    rejectSession = true;
                    Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    rejectSession = false;
                    await CheckUsesAsync(0, 0);

                    // Only this browser can resume the last use of PAIR, even after reloading checkout.
                    firstSession = true;
                    form["address.address1"] = "2 Test Street";
                    using var first = await PayAsync();
                    Assert.Contains("cs_test_previous_secret", await first.Content.ReadAsStringAsync(token));
                    firstSession = false;
                    await CheckUsesAsync(1, 0);
                    const string previousReturn = "/Checkout/StripeReturn?session_id=cs_test_previous";
                    using var externalReturn = new HttpRequestMessage(HttpMethod.Get, previousReturn);
                    externalReturn.Headers.Add("Sec-Fetch-Site", "cross-site");
                    using var landing = await client.SendAsync(externalReturn, token);
                    var landingHtml = await landing.Content.ReadAsStringAsync(token);
                    Assert.Contains("window.location.replace", landingHtml);
                    Assert.DoesNotContain("2 Test Street", landingHtml);
                    Assert.Contains("total has changed", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    Assert.Empty(sessionCalls);
                    UsePendingSession(first);
                    using var quote = await client.PostAsync("/Checkout/GetDetails", new FormUrlEncodedContent(form), token);
                    using var pricing = JsonDocument.Parse(await quote.Content.ReadAsStringAsync(token));
                    Assert.Equal(total, pricing.RootElement.GetProperty("total").GetDecimal());
                    Assert.Empty(sessionCalls);

                    // Cancelling PayPal in Stripe leaves the session open for the original buyer.
                    using var browser = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                    {
                        BaseAddress = client.BaseAddress
                    };
                    var cookies = client.DefaultRequestHeaders.GetValues("Cookie").Single();
                    browser.DefaultRequestHeaders.Add("Cookie", cookies);
                    intentStatus = "processing";
                    var waiting = await browser.GetStringAsync(previousReturn, token);
                    Assert.Contains("Waiting for payment", waiting);
                    Assert.DoesNotContain("window.location.replace", waiting);
                    sessionStatus = "complete";
                    intentStatus = "requires_payment_method";
                    Assert.Contains("Waiting for payment", await browser.GetStringAsync(previousReturn, token));
                    sessionStatus = "open";
                    using var retry = await browser.GetAsync(previousReturn, token);
                    Assert.Equal(HttpStatusCode.Redirect, retry.StatusCode);
                    Assert.Equal("/Checkout", retry.Headers.Location.OriginalString);
                    var tempData = retry.Headers.GetValues("Set-Cookie").Single(c => c.Contains("TempData")).Split(';')[0];
                    browser.DefaultRequestHeaders.Remove("Cookie");
                    browser.DefaultRequestHeaders.Add("Cookie", $"{cookies}; {tempData}");
                    using var review = await browser.GetAsync(retry.Headers.Location, token);
                    var retryHtml = await review.Content.ReadAsStringAsync(token);
                    Assert.Contains("Payment wasn’t completed", retryHtml);
                    Assert.Contains("2 Test Street", retryHtml);
                    Assert.Contains("\"tracked\":true", retryHtml);
                    Assert.DoesNotContain("cs_test_previous", retryHtml);
                    Assert.True(review.Headers.CacheControl?.NoStore);
                    Assert.Equal("CREATED", (await orders.GetOrderAsync("cs_test_previous", token)).Status);
                    await CheckUsesAsync(1, 0);
                    Assert.Equal(["GET", "GET", "GET"], sessionCalls);
                    sessionCalls.Clear();
                    Assert.Contains("cs_test_previous_secret", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    Assert.Equal(["GET"], sessionCalls);
                    await CheckUsesAsync(1, 0);

                    // A different address costs the same. Do not replace a processing session or
                    // give up its promotion if Stripe cannot confirm expiry.
                    form["address.address1"] = "1 Test Street";
                    sessionStatus = "complete";
                    Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    Assert.Equal(["GET", "GET"], sessionCalls);
                    sessionStatus = "open";
                    rejectExpiry = true;
                    Assert.Contains("INVALID", await (await PayAsync()).Content.ReadAsStringAsync(token));
                    rejectExpiry = false;
                    Assert.Equal("CREATED", (await orders.GetOrderAsync("cs_test_previous", token)).Status);
                    await CheckUsesAsync(1, 0);
                    Assert.Single(requests);
                    requests.Clear();
                }
            }
            using var response = await PayAsync();
            var body = await response.Content.ReadAsStringAsync(token);
            Assert.Contains("cs_test_checkout_secret_example", body);
            if (pair)
            {
                Assert.Equal(["GET", "GET", "GET", "POST", "GET", "POST"], sessionCalls);
                Assert.Equal("CANCELLED", (await orders.GetOrderAsync("cs_test_previous", token)).Status);
                Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence, type: "checkout.session.expired",
                    id: "cs_test_previous", status: "unpaid"));
                await CheckUsesAsync(1, 0);
            }
            Assert.DoesNotContain("sk_test_local", body);
            Assert.DoesNotContain("1 Test Street", body);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var request = Assert.Single(requests);
            Assert.Equal("Bearer sk_test_local", request.Auth);
            Assert.False(string.IsNullOrWhiteSpace(request.Key));
            Assert.Equal("embedded_page", request.Form["ui_mode"]);
            Assert.Equal("payment", request.Form["mode"]);
            Assert.EndsWith("/Checkout/StripeReturn?session_id={CHECKOUT_SESSION_ID}", request.Form["return_url"].ToString());
            Assert.Equal("Test Buyer", request.Form["payment_intent_data[shipping][name]"]);
            Assert.Equal("EX1 1EX", request.Form["payment_intent_data[shipping][address][postal_code]"]);
            Assert.DoesNotContain(request.Form.Keys, key => key.StartsWith("shipping_address_collection"));
            var unitAmount = request.Form["line_items[0][price_data][unit_amount]"].ToString();
            Assert.Equal(pair ? "1" : "2", request.Form["line_items[0][quantity]"]);
            if (pair)
            {
                var otherAmount = request.Form["line_items[1][price_data][unit_amount]"].ToString();
                Assert.Equivalent(new[] { "0", "1400" }, new[] { unitAmount, otherAmount });
                Assert.Equal("1", request.Form["line_items[1][quantity]"]);
            }
            else
            {
                Assert.Equal(unitPence.ToString(), unitAmount);
            }
            var shipping = pair ? 2 : 1;
            if (tracked)
            {
                Assert.Equal("Tracked delivery", request.Form[$"line_items[{shipping}][price_data][product_data][name]"]);
                Assert.Equal(delivery ? "325" : "775", request.Form[$"line_items[{shipping}][price_data][unit_amount]"]);
            }
            else
            {
                Assert.DoesNotContain(request.Form.Keys, key => key.StartsWith($"line_items[{shipping}]"));
            }
            var created = await orders.GetOrderAsync(SessionId, token);
            Assert.Equal("CREATED", created.Status);
            Assert.Equal("United Kingdom", created.Address.Country);
            Assert.Equal("1 Test Street", created.Address.Address1);
            Assert.Equal(tracked, created.Tracked);
            Assert.Equal(surcharge, created.SpecialDeliveryCost);
            Assert.Equal(postage, created.Postage);
            Assert.Equal(total, created.Total);
            Assert.Equal(code, created.PromotionCode);
            Assert.Equal(discount, created.Discount);
            Assert.Equal(pair ? 2 : 1, created.Items.Count);
            Assert.All(created.Items, item =>
            {
                Assert.Equal(14m, item.OriginalUnitPrice);
                Assert.Equal("Lantern House risograph (Indigo)", item.Item);
            });
            Assert.Contains(created.Items, item => item.RowPrice == unitPence / 100m);
            if (pair)
            {
                Assert.Equal(14m, Assert.Single(created.Items, item => item.RowPrice == 0m).UnitDiscount);
            }
            if (code == null)
            {
                await promotions.RemovePromotionAsync(sale.Id, token);
            }
            else
            {
                await CheckUsesAsync(pair ? 1 : 2, 0);
                await service.CancelAsync(SessionId, token);
                await CheckUsesAsync(pair ? 1 : 2, 0);
            }
            UsePendingSession(response);
            profile.UnitedKingdom.TrackingSurcharge = 9m;
            await profiles.UpdateProfileAsync(profile, token);
            const string returnUrl = "/Checkout/StripeReturn?session_id=" + SessionId;
            var pending = await client.GetStringAsync(returnUrl, token);
            Assert.Contains("Waiting for payment", pending);
            Assert.DoesNotContain("1 Test Street", pending);
            Assert.DoesNotContain("buyer@example.test", pending);

            Assert.Equal(HttpStatusCode.BadRequest, await NotifyAsync(client, totalPence, secret: "wrong"));
            Assert.Equal(HttpStatusCode.BadRequest, await NotifyAsync(client, 1));
            Assert.Equal(HttpStatusCode.BadRequest, await NotifyAsync(client, totalPence, currency: "eur"));
            Assert.Equal(HttpStatusCode.BadRequest, await NotifyAsync(client, totalPence, live: true));
            Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence, status: "unpaid"));
            Assert.Equal("CREATED", (await orders.GetOrderAsync(SessionId, token)).Status);
            Assert.False(Directory.Exists("TestEmails"));

            Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence, type: "checkout.session.async_payment_succeeded"));
            Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence));
            Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence, type: "checkout.session.expired"));
            var paid = await orders.GetOrderAsync(SessionId, token);
            Assert.Equal("COMPLETE", paid.Status);
            Assert.Equal("pi_example", paid.SaleId);
            Assert.Equal("buyer@example.test", paid.EmailAddress);
            Assert.Equal(1, (await codes.GetDownloadCodeCollectionAsync(collection.Id, token)).AssignedCodes);
            Assert.Equal(postage, paid.Postage);
            if (delivery)
            {
                Assert.Equal(4.50m, paid.DeliveryDiscount.Amount);
                Assert.Equal(sale.Id, paid.DeliveryDiscount.PromotionId);
            }
            Assert.Equal(surcharge, paid.SpecialDeliveryCost);
            var emails = Directory.GetFiles("TestEmails");
            Assert.Equal(2, emails.Length);
            foreach (var file in emails)
            {
                var content = WebUtility.HtmlDecode(await File.ReadAllTextAsync(file, token));
                Assert.Contains(tracked ? $"Delivery £{postage:F2} (tracked)" : "Delivery £0.00", content);
                Assert.Contains($"Total £{total:F2}", content);
                if (delivery)
                {
                    Assert.Contains("£4.50 saved on standard delivery", content);
                }
                else if (saleEnabled)
                {
                    Assert.Contains($"Discount £{discount:F2}", content);
                    Assert.Contains("Prints sale", content);
                }
                if (code != null)
                {
                    Assert.Contains(code, content);
                }
            }
            var email = Assert.Single(Directory.GetFiles("TestEmails", "*confirmation.html"));
            Assert.Contains("SYNTHETIC-1", await File.ReadAllTextAsync(email, token));
            if (!saleEnabled)
            {
                // A webhook can win the race with Back before the buyer has seen the return page.
                profile.UnitedKingdom.TrackingSurcharge = 3.25m;
                await profiles.UpdateProfileAsync(profile, token);
                Assert.Contains("already been paid", await (await PayAsync()).Content.ReadAsStringAsync(token));
                Assert.Single(requests);
            }
            using var visitor = new HttpClient { BaseAddress = client.BaseAddress };
            using var publicReturn = await visitor.GetAsync(returnUrl, token);
            Assert.True(publicReturn.Headers.CacheControl.NoStore);
            var statusOnly = await publicReturn.Content.ReadAsStringAsync(token);
            Assert.Contains("Payment confirmed", statusOnly);
            Assert.DoesNotContain("1 Test Street", statusOnly);
            Assert.DoesNotContain("buyer@example.test", statusOnly);
            Assert.DoesNotContain("pi_example", statusOnly);
            using var external = new HttpRequestMessage(HttpMethod.Get, returnUrl);
            external.Headers.Add("Sec-Fetch-Site", "cross-site");
            using var redirect = await visitor.SendAsync(external, token);
            var landingPage = await redirect.Content.ReadAsStringAsync(token);
            Assert.Contains("window.location.replace", landingPage);
            Assert.DoesNotContain("buyer@example.test", landingPage);
            using var confirmation = await client.GetAsync(returnUrl, token);
            var receipt = WebUtility.HtmlDecode(await confirmation.Content.ReadAsStringAsync(token));
            Assert.Contains("Payment confirmed", receipt);
            Assert.Contains("1 Test Street", receipt);
            Assert.Contains("buyer@example.test", receipt);
            Assert.Contains("pi_example", receipt);
            Assert.Contains($"Total £{total:F2}", receipt);
            Assert.DoesNotContain("SYNTHETIC-1", receipt);
            Assert.DoesNotContain("cs_test_checkout_secret", receipt);
            UsePendingSession(confirmation);
            Assert.Contains("pi_example", await client.GetStringAsync(returnUrl, token));
            await orders.MarkAsShippedAsync(SessionId, token);
            Assert.Contains("pi_example", await client.GetStringAsync(returnUrl, token));
            Assert.Equal(2, Directory.GetFiles("TestEmails").Length);

            if (code != null)
            {
                await CheckUsesAsync(pair ? 0 : 1, 1);
                if (!pair)
                {
                    Assert.Equal("SUCCESS", (await service.CompleteAsync("PAY-SYNTHETIC", "payer", token)).Status);
                    await CheckUsesAsync(0, 2);
                }
                sale.MaximumTotalUses++;
                Assert.Null(await promotions.SavePromotionAsync(sale, token));
                created.PromotionReservationId = "expiry";
                Assert.True(await scope.ServiceProvider.GetRequiredService<IPromotionOrderRepository>()
                    .TryReservePromotionsAsync("expiry", [sale.Id], token));
                await CheckUsesAsync(1, pair ? 1 : 2);
            }
            created.PaymentId = "cs_test_expired";
            await orders.SaveOrderAsync(created, token);
            Assert.Equal(HttpStatusCode.OK, await NotifyAsync(client, totalPence, type: "checkout.session.expired",
                id: created.PaymentId, status: "unpaid"));
            Assert.Equal("CANCELLED", (await orders.GetOrderAsync(created.PaymentId, token)).Status);
            if (code != null)
            {
                await CheckUsesAsync(0, pair ? 1 : 2);
            }
            await host.StopAsync(token);
        }
        finally
        {
            HypnoTech.Cms.FormClassMapping.Maps.Clear();
            Directory.SetCurrentDirectory(previousDirectory);
            await db.Client.DropDatabaseAsync(dbName, token);
            Directory.Delete(root, true);
        }
    }

    private static async Task<HttpStatusCode> NotifyAsync(HttpClient client, int amount, string type = "checkout.session.completed",
        string status = "paid", string currency = "gbp", string secret = SigningSecret,
        bool live = false, string id = SessionId)
    {
        var body = JsonSerializer.Serialize(new
        {
            id = "evt_example",
            type,
            @object = "event",
            livemode = live,
            api_version = StripeConfiguration.ApiVersion,
            data = new
            {
                @object = new
                {
                    id,
                    @object = "checkout.session",
                    mode = "payment",
                    livemode = live,
                    payment_status = status,
                    amount_total = amount,
                    currency,
                    payment_intent = "pi_example",
                    customer_details = new { email = "buyer@example.test" }
                }
            }
        });
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/Checkout/StripeWebhook");
        request.Headers.Add("Stripe-Signature", $"t={timestamp},v1={Convert.ToHexStringLower(signature)}");
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(200)]
    public async Task CreatePaymentAsync_does_not_expose_provider_errors_or_save_invalid_sessions(int status)
    {
        var calls = 0;
        await using var api = await StartApiAsync(context =>
        {
            System.Threading.Interlocked.Increment(ref calls);
            context.Response.StatusCode = status;
            return context.Response.WriteAsync(status == 200 ? "malformed" : """{"error":{"message":"private"}}""",
                context.RequestAborted);
        });
        var service = new LocalStripe(null, new ConfigurationBuilder().Build(), BaseUrl(api));
        var response = await service.CreatePaymentAsync(new CheckoutDetails(false), new PostageAddress(),
            Settings(), TestContext.Current.CancellationToken);
        Assert.Equal(1, calls);
        Assert.Equal("INVALID", response.Status);
        Assert.DoesNotContain("private", response.ValidationMessage);
        Assert.Null(response.Order);
        Assert.Null(response.ClientSecret);
    }

    [Fact]
    public async Task Cancelled_request_does_not_call_the_payment_provider()
    {
        var calls = 0;
        await using var api = await StartApiAsync(context =>
        {
            System.Threading.Interlocked.Increment(ref calls);
            return Task.CompletedTask;
        });
        var service = new LocalStripe(null, new ConfigurationBuilder().Build(), BaseUrl(api));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CreatePaymentAsync(
            new CheckoutDetails(false), new PostageAddress(), Settings(), new System.Threading.CancellationToken(true)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CanRetryPaymentAsync(
            new HypnoTech.Ecommerce.Models.Order { PaymentId = "cs_test_previous" }, Settings(),
            new System.Threading.CancellationToken(true)));
        Assert.Equal(0, calls);
    }

    private static async Task<WebApplication> StartApiAsync(RequestDelegate handler, RequestDelegate previous = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["AllowedHosts"] = "127.0.0.1";
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapPost("/v1/checkout/sessions", handler);
        if (previous != null)
        {
            app.MapGet("/v1/checkout/sessions/cs_test_previous", previous);
            app.MapPost("/v1/checkout/sessions/cs_test_previous/expire", previous);
        }
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static string BaseUrl(IHost host) => host.Services.GetRequiredService<IServer>()
        .Features.Get<IServerAddressesFeature>().Addresses.Single();

    private sealed class LocalStripe(IOrderRepository orders, IConfiguration configuration, string url)
        : StripeService(orders, configuration)
    {
        protected override StripeClient BuildClient(StripeConfig config) =>
            new StripeClient(config.SecretKey, apiBase: url,
                httpClient: new SystemNetHttpClient(maxNetworkRetries: 0, enableTelemetry: false));
    }
}
