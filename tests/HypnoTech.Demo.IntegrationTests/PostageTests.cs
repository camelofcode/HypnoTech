using HypnoTech.Ecommerce.Areas.Settings.Validation;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class PostageTests
{
    [Fact]
    public void Profile_accepts_zero_prices_and_tracking_at_no_extra_cost()
    {
        var profile = Profile(3.25m, 0m);
        profile.Name = "Local parcel";
        profile.UnitedKingdom.TrackingSurcharge = 0m;
        profile.EuropeanUnion = new();
        profile.RestOfWorld1 = new();
        profile.RestOfWorld2 = new();
        profile.RestOfWorld3 = new();

        Assert.Empty(profile.Validate());
        var details = new CheckoutDetails(true);
        Add(details, "print", "Prints", profile);
        Add(details, "print", "Prints", profile);
        Assert.True(details.Tracked);
        Assert.Equal(0m, details.TrackingSurcharge);
        Assert.Equal(3.25m, details.Postage);
        Assert.Equal(23.25m, details.Total);

        profile.UnitedKingdom.WithOthers = -0.01m;
        Assert.NotEmpty(profile.Validate());
        profile.UnitedKingdom.WithOthers = 0.001m;
        Assert.NotEmpty(profile.Validate());
    }

    [Fact]
    public void Standard_postage_uses_the_current_items_rate_and_groups_by_subcategory()
    {
        var details = new CheckoutDetails(false);
        var cd = Profile(2m, 0.50m);
        var vinyl = Profile(5m, 1m);

        Add(details, "single", "CD", cd);
        Add(details, "single", "CD", cd);
        Add(details, "album", "Vinyl", vinyl);
        Assert.Equal(7.50m, details.Postage);

        Add(details, "box", "CD", vinyl);
        Assert.Equal(8.50m, details.Postage);
        Assert.Equal(0m, details.SpecialDeliveryCost);
        Assert.Equal(48.50m, details.Total);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tracking_charges_only_the_highest_surcharge_in_either_order(bool vinylFirst)
    {
        var details = new CheckoutDetails(true);
        var cd = Profile(2m, 0.50m);
        cd.UnitedKingdom.TrackingSurcharge = 2m;
        var vinyl = Profile(5m, 1m);
        vinyl.UnitedKingdom.TrackingSurcharge = 3m;

        if (vinylFirst)
        {
            Add(details, "album", "Vinyl", vinyl);
        }
        Add(details, "single", "CD", cd);
        Add(details, "single", "CD", cd);
        if (!vinylFirst)
        {
            Add(details, "album", "Vinyl", vinyl);
        }

        Assert.True(details.Tracked);
        Assert.Equal(7.50m, details.Postage);
        Assert.Equal(3m, details.SpecialDeliveryCost);
        Assert.Equal(40.50m, details.Total);
    }

    [Fact]
    public void One_untracked_item_prevents_tracking_for_the_whole_order()
    {
        var details = new CheckoutDetails(true);
        var tracked = Profile(2m, 0.50m);
        tracked.UnitedKingdom.TrackingSurcharge = 2m;

        Add(details, "single", "CD", tracked);
        Add(details, "box", "CD", Profile(5m, 1m));
        Add(details, "album", "Vinyl", tracked);

        Assert.False(details.Tracked);
        Assert.Null(details.TrackingSurcharge);
        Assert.Equal(0m, details.SpecialDeliveryCost);
        Assert.Equal(35m, details.Total);
    }

    [Fact]
    public void Standard_delivery_quotes_the_selected_regions_upgrade_without_charging_it()
    {
        var details = new CheckoutDetails(false);
        var profile = Profile(2m, 0.50m);
        profile.RestOfWorld3 = new PostageRegion { Alone = 12m, WithOthers = 4m, TrackingSurcharge = 6.25m };

        Add(details, "single", "CD", profile, "ROW3");

        Assert.Equal(6.25m, details.TrackingSurcharge);
        Assert.False(details.Tracked);
        Assert.Equal(22m, details.Total);
    }

    private static PostageProfile Profile(decimal first, decimal additional) => new()
    {
        UnitedKingdom = new PostageRegion { Alone = first, WithOthers = additional }
    };

    private static void Add(CheckoutDetails details, string id, string category, PostageProfile profile,
        string region = "UK") =>
        details.AddItem(new BasketItemSummary { MerchId = id },
            new MerchItem { Id = id, SubCategory = category, Name = id, Price = "10" }, profile, region);
}
