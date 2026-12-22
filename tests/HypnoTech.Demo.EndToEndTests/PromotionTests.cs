using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class PromotionTests(DemoEndToEndFixture fixture) : DemoPageTest(fixture)
{
    [Fact]
    public Task Promotions_save_independent_qualifiers_and_rewards_on_mobile() =>
        RunJourneyAsync(nameof(Promotions_save_independent_qualifiers_and_rewards_on_mobile), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Print and audio");
            await add.GetByLabel("Offer type").SelectOptionAsync("BuyXGetY");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Discount value").FillAsync("50");
            await add.GetByLabel("Maximum uses per order").FillAsync("1");
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Amber").CheckAsync();
            await add.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Indigo").CheckAsync();
            await add.GetByLabel("Reward items").SelectOptionAsync("selected");
            var reward = add.Locator(".reward-products");
            await add.GetByText("Save").ClickAsync();
            await Expect(page.GetByText("Choose at least one reward item.")).ToBeVisibleAsync();
            await reward.GetByLabel("Listening room field notes").CheckAsync();
            await add.GetByText("Save").ClickAsync();

            var saved = page.Locator("details").Filter(new() { HasText = "Print and audio" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("Automatic");
            await saved.Locator("summary").ClickAsync();
            await Expect(saved.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Amber")).ToBeCheckedAsync();
            await Expect(saved.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Indigo")).ToBeCheckedAsync();
            await Expect(saved.Locator(".reward-products").GetByLabel("Listening room field notes")).ToBeCheckedAsync();
            await Expect(saved.GetByLabel("Maximum uses per order")).ToHaveValueAsync("1");
            Assert.True(await saved.EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await saved.GetByLabel("Offer type").SelectOptionAsync("Sale");
            await Expect(saved.GetByLabel("Reward items")).ToBeHiddenAsync();
            await saved.GetByText("Cancel").ClickAsync();
            await saved.Locator("summary").ClickAsync();
            await Expect(saved.GetByLabel("Reward items")).ToHaveValueAsync("selected");
            await DeleteAsync(page, saved);
        }, new ViewportSize { Width = 390, Height = 844 });

    [Fact]
    public Task Promotions_keep_dates_and_selections_after_validation_and_can_change_type() =>
        RunJourneyAsync(nameof(Promotions_keep_dates_and_selections_after_validation_and_can_change_type), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/PostageProfiles");
            await page.GetByRole(AriaRole.Link, new() { Name = "Promotions" }).ClickAsync();
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Weekend sale");
            await add.GetByLabel("Starts").FillAsync("2099-04-10T12:30");
            await add.GetByLabel("Ends").FillAsync("2099-04-09T12:30");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Shop · Prints").CheckAsync();
            await add.GetByLabel("Discount value").FillAsync("20");
            await add.GetByText("Save").ClickAsync();
            await Expect(page.GetByText("The end must be after the start.")).ToBeVisibleAsync();
            await Expect(add.Locator(".qualifying-products").GetByLabel("Shop · Prints")).ToBeCheckedAsync();
            await add.GetByLabel("Ends").FillAsync("2099-04-12T12:30");
            await add.GetByText("Save").ClickAsync();

            var saved = page.Locator("details").Filter(new() { HasText = "Weekend sale" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("Scheduled");
            await saved.Locator("summary").ClickAsync();
            await Expect(saved.GetByLabel("Starts")).ToHaveValueAsync("2099-04-10T12:30");
            await Expect(saved.Locator(".qualifying-products").GetByLabel("Shop · Prints")).ToBeCheckedAsync();
            await saved.GetByLabel("Offer type").SelectOptionAsync("MoneyOff");
            await saved.GetByLabel("Qualifying items").SelectOptionAsync("whole");
            await saved.GetByLabel("Promotion code").FillAsync("THANKYOU5");
            await saved.GetByLabel("Discount type").SelectOptionAsync("FixedAmount");
            await saved.GetByLabel("Discount value").FillAsync("5");
            await saved.GetByLabel("Minimum spend").FillAsync("25");
            await saved.GetByLabel("Enabled").UncheckAsync();
            await saved.GetByText("Save").ClickAsync();
            await Expect(saved.Locator("summary")).ToContainTextAsync("THANKYOU5");
            await Expect(saved.Locator("summary")).ToContainTextAsync("Disabled");
            await saved.Locator("summary").ClickAsync();
            await Expect(saved.GetByLabel("Minimum spend")).ToHaveValueAsync("25.00");
            await Expect(saved.GetByLabel("Qualifying items")).ToHaveValueAsync("whole");
            await Expect(saved.GetByLabel("Discount type")).ToHaveValueAsync("FixedAmount");
            await DeleteAsync(page, saved);
        });

    [Fact]
    public Task Automatic_sale_tracks_the_selected_variant_and_reprices_at_checkout() =>
        RunJourneyAsync(nameof(Automatic_sale_tracks_the_selected_variant_and_reprices_at_checkout), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Indigo weekend");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Starts").FillAsync("2020-01-01T09:00");
            await add.GetByLabel("Ends").FillAsync("2099-01-01T09:00");
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Indigo").CheckAsync();
            await add.GetByLabel("Discount value").FillAsync("20");
            await add.GetByLabel("Maximum uses per order").FillAsync("1");
            await add.GetByText("Save").ClickAsync();
            var saved = page.Locator("details").Filter(new() { HasText = "Indigo weekend" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("Enabled");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync(Fixture.WebsiteUrl);
            var print = shop.Locator(".product-card").Filter(new() { HasText = "Lantern House risograph" });
            await Expect(print).ToContainTextAsync("From £11.20");
            await shop.GetByRole(AriaRole.Link, new() { Name = "Shop", Exact = true }).ClickAsync();
            await Expect(shop.GetByTestId("shop-list")).ToBeVisibleAsync();
            await Expect(print).ToContainTextAsync("Indigo weekend");
            await Expect(print.Locator("s")).ToHaveTextAsync("£14.00");
            await print.GetByRole(AriaRole.Link).ClickAsync();
            var option = shop.GetByLabel("Choose an option");
            await option.SelectOptionAsync(new SelectOptionValue { Label = "Amber" });
            var price = shop.Locator(".product-price");
            await Expect(price).ToHaveTextAsync("£14.00", new() { UseInnerText = true });
            await option.SelectOptionAsync(new SelectOptionValue { Label = "Indigo" });
            await Expect(price).ToContainTextAsync("£11.20", new() { UseInnerText = true });
            await Expect(price).ToContainTextAsync("Indigo weekend", new() { UseInnerText = true });

            await shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            var drawer = shop.GetByTestId("persistent-basket");
            await Expect(drawer).ToContainTextAsync("Indigo weekend");
            await Expect(drawer).ToContainTextAsync("£2.80");
            await Expect(drawer.Locator(".drawer-cart-summary")).ToContainTextAsync("£11.20");
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/Cart");
            var cart = shop.GetByTestId("cart-page");
            await Expect(cart).ToContainTextAsync("Indigo weekend");
            await Expect(cart).ToContainTextAsync("£11.20");
            await cart.GetByText("Review demo checkout").ClickAsync();
            await shop.GetByLabel("Delivery country").SelectOptionAsync("GB");
            var total = shop.Locator(".order-summary .total dd");
            await Expect(total).ToHaveTextAsync("£14.70");
            await shop.GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£29.70");
            await Expect(shop.Locator(".checkout-row")).ToHaveCountAsync(2);
            await Expect(shop.Locator(".order-summary")).ToContainTextAsync("£2.80");
            await shop.Locator(".checkout-row").Filter(new() { HasText = "Indigo weekend" }).GetByText("Remove").ClickAsync();
            await Expect(total).ToHaveTextAsync("£14.70");

            await saved.Locator("summary").ClickAsync();
            await saved.GetByLabel("Ends").FillAsync("2020-01-02T09:00");
            await saved.GetByText("Save").ClickAsync();
            await Expect(saved.Locator("summary")).ToContainTextAsync("Expired");
            await shop.GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£32.50");
            await Expect(shop.Locator("#checkout")).Not.ToContainTextAsync("Indigo weekend");
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/Shop");
            await Expect(print).Not.ToContainTextAsync("Indigo weekend");
            await Expect(print).ToContainTextAsync("£14.00");
            await saved.Locator("summary").ClickAsync();
            await DeleteAsync(page, saved);
        });

    private static async Task DeleteAsync(IPage page, ILocator saved)
    {
        await saved.GetByText("Delete").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete promotion" }).ClickAsync();
        await Expect(saved).ToHaveCountAsync(0);
    }
}
