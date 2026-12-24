using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HypnoTech.Demo.EndToEndTests;

[Collection(DemoEndToEndCollection.Name)]
public sealed class PostageProfileTests(DemoEndToEndFixture fixture) : DemoPageTest(fixture)
{
    [Fact]
    public Task Profiles_expand_validate_save_cancel_and_delete_on_mobile() =>
        RunJourneyAsync(nameof(Profiles_expand_validate_save_cancel_and_delete_on_mobile), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/PostageProfiles");
            var add = page.Locator("details").Filter(new() { HasText = "Add Postage Profile" });
            await add.Locator("summary").ClickAsync();
            await add.GetByLabel("Profile name").FillAsync("Test parcel");
            var rates = add.Locator("fieldset");
            await Expect(rates).ToHaveCountAsync(5);
            foreach (var region in await rates.AllAsync())
            {
                await region.GetByLabel("First item").FillAsync("0");
                await region.GetByLabel("Additional item").FillAsync("0");
            }
            await rates.First.GetByLabel("First item").FillAsync("3.25");
            await rates.Last.GetByLabel("Offer tracked delivery").CheckAsync();
            var surcharge = rates.Last.GetByLabel("Surcharge");
            await Expect(surcharge).ToBeVisibleAsync();
            await surcharge.FillAsync("-1");
            await add.GetByText("Save").ClickAsync();
            await Expect(surcharge).ToBeFocusedAsync();
            await surcharge.FillAsync("0");
            await add.GetByText("Save").ClickAsync();

            var saved = page.Locator("details").Filter(new() { HasText = "Test parcel" });
            await saved.Locator("summary").ClickAsync();
            var tracked = saved.Locator("fieldset").Last.GetByLabel("Offer tracked delivery");
            await Expect(tracked).ToBeCheckedAsync();
            await Expect(saved.Locator("fieldset").First.GetByLabel("Additional item")).ToHaveValueAsync("0.00");
            await Expect(saved.Locator("fieldset").Last.GetByLabel("First item")).ToHaveValueAsync("0.00");
            await Expect(saved.Locator("fieldset").Last.GetByLabel("Surcharge")).ToHaveValueAsync("0.00");
            await tracked.UncheckAsync();
            await saved.GetByText("Cancel").ClickAsync();
            await Expect(tracked).ToBeHiddenAsync();
            await saved.Locator("summary").ClickAsync();
            await Expect(tracked).ToBeCheckedAsync();
            Assert.True(await saved.EvaluateAsync<bool>("el => el.scrollWidth <= el.clientWidth"));
            await saved.GetByText("Delete").ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Delete profile" }).ClickAsync();
            await Expect(saved).ToHaveCountAsync(0);
        }, new ViewportSize { Width = 390, Height = 844 });

    [Fact]
    public Task Mixed_basket_uses_the_highest_enabled_regional_surcharge_once() =>
        RunJourneyAsync(nameof(Mixed_basket_uses_the_highest_enabled_regional_surcharge_once), async page =>
        {
            await LoginAsync(page);
            await page.GotoAsync($"{Fixture.AdminUrl}/Settings/PostageProfiles");
            var letter = page.Locator("details").Filter(new() { HasText = "Large letter" });
            await letter.Locator("summary").ClickAsync();
            await Expect(letter.GetByText("Delete")).ToHaveCountAsync(0);
            var eu = letter.GetByRole(AriaRole.Group, new() { Name = "European Union" });
            var offer = eu.GetByLabel("Offer tracked delivery");
            await Expect(offer).Not.ToBeCheckedAsync();
            await offer.CheckAsync();
            await eu.GetByLabel("Surcharge").FillAsync("7.25");
            await letter.GetByText("Save").ClickAsync();
            await letter.Locator("summary").ClickAsync();
            await Expect(eu.GetByLabel("Surcharge")).ToHaveValueAsync("7.25");

            var shop = await page.Context.NewPageAsync();
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/listening-room-field-notes");
            var add = shop.GetByRole(AriaRole.Button, new() { Name = "Add to basket", Exact = true });
            await add.ClickAsync();
            await Expect(shop.GetByTestId("persistent-basket")).ToContainTextAsync("Listening room field notes");
            await shop.GotoAsync($"{Fixture.WebsiteUrl}/shop/lantern-house-risograph");
            await shop.GetByLabel("Choose an option").SelectOptionAsync(new SelectOptionValue { Label = "Indigo" });
            await add.ClickAsync();
            await shop.GetByTestId("persistent-basket").GetByText("Review demo checkout").ClickAsync();
            var country = shop.GetByLabel("Delivery country");
            var method = shop.GetByLabel("Delivery method");
            var total = shop.Locator(".order-summary .total dd");
            await country.SelectOptionAsync("GB");
            await Expect(total).ToHaveTextAsync("£26.00");
            await method.SelectOptionAsync(new SelectOptionValue { Label = "Tracked delivery (£9.50)" });
            await Expect(total).ToHaveTextAsync("£30.00");
            var notes = shop.Locator(".checkout-row").Filter(new() { HasText = "Listening room field notes" });
            await notes.GetByLabel("Increase quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£37.00");
            await Expect(shop.Locator("#cart-counter span")).ToHaveTextAsync("3");
            await country.SelectOptionAsync("FR");
            await Expect(total).ToHaveTextAsync("£46.75");
            await Expect(method.Locator("option:checked")).ToHaveTextAsync("Tracked delivery (£19.75)");

            await offer.UncheckAsync();
            await letter.GetByText("Save").ClickAsync();
            await letter.Locator("summary").ClickAsync();
            await Expect(offer).Not.ToBeCheckedAsync();
            await notes.GetByLabel("Reduce quantity").ClickAsync();
            await Expect(total).ToHaveTextAsync("£32.00");
            await Expect(method.Locator("option")).ToHaveCountAsync(1);
            await Expect(shop.GetByText("Tracked upgrade")).ToBeHiddenAsync();
            await notes.GetByText("Remove").ClickAsync();
            await Expect(total).ToHaveTextAsync("£21.00");
            await Expect(method.Locator("option")).ToHaveCountAsync(2);
            await method.SelectOptionAsync(new SelectOptionValue { Label = "Tracked delivery (£13.50)" });
            await Expect(total).ToHaveTextAsync("£27.50");
            await country.SelectOptionAsync("US");
            await Expect(total).ToHaveTextAsync("£23.00");
            await Expect(method.Locator("option")).ToHaveCountAsync(1);
            await shop.Locator("#checkout").GetByText("Clear basket").ClickAsync();
            await Expect(method).ToBeHiddenAsync();
        });
}
