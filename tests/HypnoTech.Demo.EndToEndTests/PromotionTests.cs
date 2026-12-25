using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class PromotionTests(DemoEndToEndFixture fixture) : DemoPageTest(fixture)
{
    [Fact]
    public Task Free_uk_delivery_can_be_previewed_applied_automatically_or_unlocked_with_a_code() =>
        RunJourneyAsync(nameof(Free_uk_delivery_can_be_previewed_applied_automatically_or_unlocked_with_a_code), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Postage offer");
            await add.GetByLabel("Offer type").SelectOptionAsync("FreeDelivery");
            await Expect(add.GetByLabel("Discount value")).ToBeHiddenAsync();
            await Expect(add.GetByLabel("Qualifying items")).ToBeHiddenAsync();
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Minimum spend").FillAsync("28");
            await add.GetByLabel("Maximum total uses").FillAsync("1");
            await add.GetByText("Preview basket").ClickAsync();
            var preview = add.Locator(".promotion-preview");
            await preview.GetByLabel("Basket item").SelectOptionAsync(
                new SelectOptionValue { Label = "Lantern House risograph · Amber" });
            await preview.GetByText("Add item", new() { Exact = true }).ClickAsync();
            await Expect(preview).ToContainTextAsync("£14.00 more");
            await preview.GetByLabel("Increase quantity").ClickAsync();
            await Expect(preview).ToContainTextAsync("qualifies for free UK standard delivery");
            await add.GetByText("Save", new() { Exact = true }).ClickAsync();
            var saved = page.Locator("details").Filter(new() { HasText = "Postage offer" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("Free UK delivery from £28.00");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            await shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            var drawer = shop.GetByTestId("persistent-basket");
            await Expect(drawer).ToContainTextAsync("£14.00 more");
            await drawer.GetByText("Review demo checkout").ClickAsync();
            var checkout = shop.GetByTestId("checkout-page");
            var total = checkout.Locator(".total dd");
            var country = shop.GetByLabel("Delivery country");
            await country.SelectOptionAsync("GB");
            await Expect(total).ToHaveTextAsync("£17.50");
            await checkout.GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£28.00");
            await Expect(checkout).ToContainTextAsync("You save £4.50");
            await shop.GetByLabel("Delivery method").SelectOptionAsync(new SelectOptionValue { Index = 1 });
            await Expect(total).ToHaveTextAsync("£32.00");
            await shop.GetByLabel("Delivery method").SelectOptionAsync(new SelectOptionValue { Index = 0 });
            await country.SelectOptionAsync("FR");
            await Expect(total).ToHaveTextAsync("£37.00");

            await saved.Locator("summary").ClickAsync();
            await saved.GetByLabel("Promotion code").FillAsync("POST");
            await saved.GetByText("Save", new() { Exact = true }).ClickAsync();
            await Expect(saved.Locator("summary")).ToContainTextAsync("POST");
            await country.SelectOptionAsync("GB");
            await Expect(total).ToHaveTextAsync("£32.50");
            await checkout.GetByLabel("Discount code").FillAsync("post");
            await checkout.GetByText("Apply", new() { Exact = true }).ClickAsync();
            await Expect(total).ToHaveTextAsync("£28.00");
            await checkout.GetByLabel("Reduce quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£17.50");
            await Expect(checkout).ToContainTextAsync("£14.00 more");
            await page.ReloadAsync();
            await Expect(saved.Locator("summary")).ToContainTextAsync("0 redeemed · 0 reserved · 1 remaining");
            await saved.Locator("summary").ClickAsync();
            await DeleteAsync(page, saved);
        });

    [Fact]
    public Task A_disabled_draft_can_be_previewed_and_repriced_on_mobile_without_saving() =>
        RunJourneyAsync(nameof(A_disabled_draft_can_be_previewed_and_repriced_on_mobile_without_saving), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Try a pair");
            await add.GetByLabel("Offer type").SelectOptionAsync("BuyXGetY");
            await add.GetByLabel("Promotion code").FillAsync("NOTES");
            await add.GetByLabel("Discount value").FillAsync("50");
            await add.GetByLabel("Maximum uses per order").FillAsync("1");
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Amber").CheckAsync();
            await add.GetByRole(AriaRole.Button, new() { Name = "Preview basket" }).ClickAsync();
            var preview = add.Locator(".promotion-preview");
            var subtotal = preview.Locator(".preview-subtotal");
            async Task AddAsync(string name)
            {
                await preview.GetByLabel("Basket item").SelectOptionAsync(new SelectOptionValue { Label = name });
                await preview.GetByText("Add item", new() { Exact = true }).ClickAsync();
            }

            await AddAsync("Lantern House risograph · Amber");
            await Expect(preview).ToContainTextAsync("Choose at least one reward item.");
            await add.Locator(".reward-products").GetByLabel("Listening room field notes").CheckAsync();
            await Expect(subtotal).ToHaveTextAsync("£14.00");
            await Expect(preview).ToContainTextAsync("1 more reward item");
            var print = preview.Locator(".preview-line").Filter(new() { HasText = "Amber" });
            await print.GetByLabel("Increase quantity").ClickAsync();
            await Expect(subtotal).ToHaveTextAsync("£28.00");
            await print.GetByLabel("Reduce quantity").ClickAsync();
            await Expect(subtotal).ToHaveTextAsync("£14.00");
            await AddAsync("Listening room field notes");
            await Expect(subtotal).ToHaveTextAsync("£17.25");
            await Expect(preview).ToContainTextAsync("Code applied");
            await Expect(preview).ToContainTextAsync("Try a pair");
            await preview.Locator(".preview-line").Filter(new() { HasText = "field notes" })
                .GetByLabel("Increase quantity").ClickAsync();
            await Expect(subtotal).ToHaveTextAsync("£23.75");
            await Expect(preview.Locator("s")).ToHaveCountAsync(1);
            await add.GetByLabel("Discount value").FillAsync("100");
            await Expect(subtotal).ToHaveTextAsync("£20.50");
            await print.GetByLabel("Reduce quantity").ClickAsync();
            await Expect(subtotal).ToHaveTextAsync("£13.00");
            await Expect(preview).ToContainTextAsync("1 more qualifying item");
            await Expect(preview.Locator("s")).ToHaveCountAsync(0);
            Assert.True(await preview.EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await preview.GetByText("Clear basket").ClickAsync();
            await Expect(subtotal).ToHaveCountAsync(0);
            await Expect(add.GetByLabel("Enabled")).Not.ToBeCheckedAsync();
            await Expect(add.GetByLabel("Discount value")).ToHaveValueAsync("100");
            await page.ReloadAsync();
            await Expect(page.GetByText("Try a pair")).ToHaveCountAsync(0);
        }, new ViewportSize { Width = 390, Height = 844 });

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
            await saved.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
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
            await saved.Locator("summary").ClickAsync();
            await saved.GetByText("Preview basket").ClickAsync();
            var preview = saved.Locator(".promotion-preview");
            await preview.GetByLabel("Basket item").SelectOptionAsync(new SelectOptionValue { Label = "Lantern House risograph · Indigo" });
            await preview.GetByText("Add item").ClickAsync();
            await Expect(preview.Locator(".preview-subtotal")).ToHaveTextAsync("£11.20");
            await saved.GetByLabel("Discount value").FillAsync("10");
            await Expect(preview.Locator(".preview-subtotal")).ToHaveTextAsync("£12.60");
            await saved.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
            await saved.Locator("summary").ClickAsync();
            await Expect(saved.GetByLabel("Discount value")).ToHaveValueAsync("20");
            await Expect(preview).ToBeHiddenAsync();
            await saved.GetByText("Preview basket").ClickAsync();
            await Expect(preview.Locator(".preview-line")).ToHaveCountAsync(0);
            await saved.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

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
            await saved.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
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

    [Fact]
    public Task Shoppers_can_choose_a_half_price_reward_and_removing_the_print_restores_its_price() =>
        RunJourneyAsync(nameof(Shoppers_can_choose_a_half_price_reward_and_removing_the_print_restores_its_price), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Half-price field notes");
            await add.GetByLabel("Offer type").SelectOptionAsync("BuyXGetY");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Discount value").FillAsync("50");
            await add.GetByLabel("Maximum uses per order").FillAsync("1");
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Lantern House risograph · Amber").CheckAsync();
            await add.Locator(".reward-products").GetByLabel("Listening room field notes").CheckAsync();
            await add.GetByText("Save").ClickAsync();
            var saved = page.Locator("details").Filter(new() { HasText = "Half-price field notes" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("Buy 1 get 1");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            await shop.GetByLabel("Choose an option").SelectOptionAsync(new SelectOptionValue { Label = "Amber" });
            await shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            var drawer = shop.GetByTestId("persistent-basket");
            await Expect(drawer.Locator(".drawer-cart-row")).ToHaveCountAsync(1);
            await Expect(drawer.Locator(".drawer-cart-summary")).ToContainTextAsync("£14.00");
            await Expect(drawer.Locator(".basket-reward")).ToContainTextAsync("Listening room field notes");
            await Expect(drawer.GetByText("Add for £3.25")).ToBeVisibleAsync();

            await shop.GotoAsync($"{Fixture.WebsiteUrl}/Cart");
            var cart = shop.GetByTestId("cart-page");
            await shop.SetViewportSizeAsync(390, 844);
            var pick = cart.Locator(".basket-reward");
            await Expect(pick).ToContainTextAsync("Half-price field notes");
            Assert.True(await pick.EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await pick.GetByText("Add for £3.25").ClickAsync();
            await Expect(pick).ToHaveCountAsync(0);
            await Expect(cart.Locator(".cart-row")).ToHaveCountAsync(2);
            await Expect(cart.Locator(".total dd")).ToHaveTextAsync("£17.25");
            await cart.GetByText("Review demo checkout").ClickAsync();
            var checkout = shop.GetByTestId("checkout-page");
            var total = checkout.Locator(".total dd");
            await shop.GetByLabel("Delivery country").SelectOptionAsync("GB");
            await Expect(total).ToHaveTextAsync("£22.75");
            var rows = checkout.Locator(".checkout-row");
            await rows.Filter(new() { HasText = "Listening room" }).GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£29.75");
            await Expect(rows).ToHaveCountAsync(3);
            await rows.Filter(new() { HasText = "Amber" }).GetByText("Remove").ClickAsync();
            await Expect(total).ToHaveTextAsync("£15.50");
            await Expect(rows).ToHaveCountAsync(1);
            await Expect(rows).Not.ToContainTextAsync("Half-price field notes");
            await saved.Locator("summary").ClickAsync();
            await DeleteAsync(page, saved);
        });

    [Fact]
    public Task A_mix_and_match_code_offers_a_free_second_copy_and_charges_postage_for_both() =>
        RunJourneyAsync(nameof(A_mix_and_match_code_offers_a_free_second_copy_and_charges_postage_for_both), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Print pair");
            await add.GetByLabel("Offer type").SelectOptionAsync("BuyXGetY");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Promotion code").FillAsync("PAIR");
            await add.GetByLabel("Maximum total uses").FillAsync("1");
            await add.GetByLabel("Discount value").FillAsync("100");
            await add.GetByLabel("Qualifying items").SelectOptionAsync("selected");
            await add.Locator(".qualifying-products").GetByLabel("Shop · Prints").CheckAsync();
            await add.Locator(".reward-products").GetByLabel("Shop · Prints").CheckAsync();
            await add.GetByText("Save").ClickAsync();
            var saved = page.Locator("details").Filter(new() { HasText = "Print pair" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("PAIR");
            await Expect(saved.Locator("summary")).ToContainTextAsync("0 redeemed · 0 reserved · 1 remaining");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            await shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true }).ClickAsync();
            var drawer = shop.GetByTestId("persistent-basket");
            await Expect(drawer.Locator(".drawer-cart-summary")).ToContainTextAsync("£14.00");
            await Expect(drawer.Locator(".basket-reward")).ToHaveCountAsync(0);
            await drawer.GetByLabel("Discount code").FillAsync("pair");
            await drawer.GetByText("Apply", new() { Exact = true }).ClickAsync();
            await Expect(drawer).ToContainTextAsync("1 more reward item");
            var amber = drawer.Locator(".basket-reward").Filter(new() { HasText = "Amber" });
            await amber.GetByText("Add free").ClickAsync();
            await Expect(drawer).ToContainTextAsync("Code applied");
            await Expect(drawer.Locator(".drawer-cart-row")).ToHaveCountAsync(2);
            await Expect(drawer.Locator(".drawer-cart-items")).ToContainTextAsync("£0.00");
            await drawer.GetByText("Review demo checkout").ClickAsync();
            await shop.GetByLabel("Delivery country").SelectOptionAsync("GB");
            var total = shop.GetByTestId("checkout-page").Locator(".total dd");
            await Expect(total).ToHaveTextAsync("£18.50");
            // Reviewing delivery is still a quote. Only starting payment should reserve the use.
            await page.ReloadAsync();
            await Expect(saved.Locator("summary")).ToContainTextAsync("0 redeemed · 0 reserved · 1 remaining");
            await shop.GetByTestId("checkout-page").GetByText("Remove code").ClickAsync();
            await Expect(total).ToHaveTextAsync("£32.50");
            await saved.Locator("summary").ClickAsync();
            await DeleteAsync(page, saved);
        });

    [Fact]
    public Task A_code_follows_the_basket_and_rechecks_eligibility_after_quantity_changes() =>
        RunJourneyAsync(nameof(A_code_follows_the_basket_and_rechecks_eligibility_after_quantity_changes), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/Promotions");
            var add = page.Locator("details").Filter(new() { HasText = "Add Promotion" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Mailing list offer");
            await add.GetByLabel("Offer type").SelectOptionAsync("MoneyOff");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Promotion code").FillAsync("THANKYOU5");
            await add.GetByLabel("Minimum spend").FillAsync("25");
            await add.GetByLabel("Discount type").SelectOptionAsync("FixedAmount");
            await add.GetByLabel("Discount value").FillAsync("5");
            await add.GetByText("Save").ClickAsync();
            var saved = page.Locator("details").Filter(new() { HasText = "Mailing list offer" });
            await Expect(saved.Locator("summary")).ToContainTextAsync("THANKYOU5");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            var addItem = shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true });
            await addItem.ClickAsync();
            var drawer = shop.GetByTestId("persistent-basket");
            var entry = drawer.GetByLabel("Discount code");
            await entry.FillAsync("wrong");
            await entry.PressAsync("Enter");
            await Expect(drawer).ToContainTextAsync("invalid");
            await entry.FillAsync(" thankyou5 ");
            await drawer.GetByText("Apply", new() { Exact = true }).ClickAsync();
            await Expect(drawer).ToContainTextAsync("£11.00 more");

            await shop.GotoAsync($"{Fixture.WebsiteUrl}/Cart");
            var cart = shop.GetByTestId("cart-page");
            await Expect(cart).ToContainTextAsync("£11.00 more");
            await cart.GetByText("Review demo checkout").ClickAsync();
            var checkout = shop.GetByTestId("checkout-page");
            await shop.GetByLabel("Delivery country").SelectOptionAsync("GB");
            var total = checkout.Locator(".total dd");
            await Expect(total).ToHaveTextAsync("£17.50");
            await Expect(checkout).ToContainTextAsync("£11.00 more");
            await checkout.GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£27.50");
            await Expect(checkout).ToContainTextAsync("Mailing list offer");
            await Expect(checkout).ToContainTextAsync("Code applied");

            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Promotion name").FillAsync("Better automatic sale");
            await add.GetByLabel("Enabled").CheckAsync();
            await add.GetByLabel("Discount value").FillAsync("20");
            await add.GetByText("Save").ClickAsync();
            var automatic = page.Locator("details").Filter(new() { HasText = "Better automatic sale" });
            await automatic.Locator("summary").ClickAsync();
            var delivery = shop.GetByLabel("Delivery method");
            await delivery.SelectOptionAsync(new SelectOptionValue { Label = "Tracked delivery (£8.50)" });
            await Expect(total).ToHaveTextAsync("£30.90");
            await Expect(checkout).ToContainTextAsync("automatic offers already save");
            await Expect(checkout).Not.ToContainTextAsync("Mailing list offer");
            await DeleteAsync(page, automatic);
            await delivery.SelectOptionAsync(new SelectOptionValue { Label = "Standard delivery (£4.50)" });
            await Expect(total).ToHaveTextAsync("£27.50");
            await Expect(checkout).ToContainTextAsync("Code applied");
            await shop.SetViewportSizeAsync(390, 844);
            await delivery.SelectOptionAsync(new SelectOptionValue { Label = "Tracked delivery (£8.50)" });
            Assert.True(await checkout.Locator(".discount-code").EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await Expect(total).ToHaveTextAsync("£31.50");
            await checkout.GetByText("Remove code").ClickAsync();
            await Expect(total).ToHaveTextAsync("£36.50");
            await Expect(checkout).Not.ToContainTextAsync("Mailing list offer");
            await checkout.GetByLabel("Discount code").FillAsync("THANKYOU5");
            await checkout.GetByText("Apply", new() { Exact = true }).ClickAsync();
            await Expect(total).ToHaveTextAsync("£31.50");
            await checkout.GetByText("Clear basket").ClickAsync();
            await Expect(checkout.GetByText("Your basket is empty.")).ToBeVisibleAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            await addItem.ClickAsync();
            await Expect(drawer.GetByLabel("Discount code")).ToHaveValueAsync("");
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
