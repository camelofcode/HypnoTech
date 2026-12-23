using System;
using System.Linq;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class BasketPricingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 18, 0, 0, TimeSpan.Zero);

    private static MerchItem[] Catalogue() =>
    [
        new() { Id = "album", Name = "Album", Category = "Music", SubCategory = "CD", Price = "12.00" },
        new() { Id = "ep", Name = "EP", Category = "Music", SubCategory = "CD", Price = "8.00" },
        new() { Id = "live", Name = "Live", Category = "Music", SubCategory = "CD", Price = "10.00", DownloadCodeId = "live-codes" }
    ];

    private static BasketSummary Basket(params string[] products) => new()
    {
        Items = products.Select(id => new BasketItemSummary { MerchId = id }).ToList()
    };

    private static Promotion Discovery() => new()
    {
        Id = "discovery",
        Name = "Discover another artist",
        Enabled = true,
        Type = PromotionType.BuyXGetY,
        DiscountType = DiscountType.Percentage,
        DiscountAmount = 50m,
        QualifyingProducts = [new() { MerchId = "album" }],
        RewardProducts = [new() { MerchId = "ep" }, new() { MerchId = "live" }],
        MaximumUsesPerOrder = 1
    };

    private static Promotion FreeDelivery(string code = null) => new()
    {
        Id = "delivery",
        Name = "Free UK delivery",
        Type = PromotionType.FreeDelivery,
        Enabled = true,
        MinimumSpend = 25m,
        MaximumTotalUses = 2,
        Code = code
    };

    [Fact]
    public void Free_uk_delivery_uses_the_discounted_goods_total_and_reserves_only_real_savings()
    {
        var pricing = new BasketPricing(Basket("album", "ep", "live"), Catalogue());
        var delivery = FreeDelivery();
        var offers = new[] { Discovery(), delivery };
        var preview = pricing.Calculate(offers, Now);
        Assert.Contains("free UK standard delivery", preview.DeliveryMessage);
        Assert.Null(preview.DeliveryDiscount);
        Assert.Empty(preview.GetLimitedPromotionIds());

        pricing.Delivery = ("UK", 4.50m);
        var quote = pricing.Calculate(offers, Now);
        Assert.Equal(25m, quote.SubTotal);
        Assert.Equal(5m, quote.Discount);
        Assert.Equal(4.50m, quote.DeliveryDiscount.Amount);
        Assert.Equal(["delivery"], quote.GetLimitedPromotionIds());

        delivery.MinimumSpend = 25.01m;
        var below = pricing.Calculate(offers, Now);
        Assert.Null(below.DeliveryDiscount);
        Assert.Contains("£0.01 more", below.DeliveryMessage);
        delivery.MinimumSpend = 25m;
        pricing.Delivery = ("EU", 8m);
        Assert.Null(pricing.Calculate(offers, Now).DeliveryDiscount);
        pricing.Delivery = ("UK", 0m);
        Assert.Empty(pricing.Calculate(offers, Now).GetLimitedPromotionIds());
    }

    [Fact]
    public void Delivery_codes_respect_the_destination_dates_and_usage_limits()
    {
        var basket = Basket("album", "ep", "live");
        var offer = FreeDelivery("POST");
        var pricing = new BasketPricing(basket, Catalogue()) { Delivery = ("UK", 4m) };
        Assert.Null(pricing.Calculate([offer], Now).DeliveryDiscount);
        basket.PromotionCode = " post ";
        pricing = new BasketPricing(basket, Catalogue()) { Delivery = ("UK", 4m) };
        var quote = pricing.Calculate([offer], Now);
        Assert.Equal("POST", quote.AppliedPromotionCode);
        Assert.Equal("delivery", quote.DeliveryDiscount.PromotionId);
        Assert.Contains("£4.00", quote.PromotionCodeMessage);
        offer.ReservedUses = 2;
        Assert.Contains("reserved", pricing.Calculate([offer], Now).PromotionCodeMessage);
        offer.ReservedUses = 0;
        offer.EndsAt = Now;
        Assert.Null(pricing.Calculate([offer], Now).DeliveryDiscount);
        offer.EndsAt = null;
        pricing.Delivery = ("EU", 7.50m);
        var overseas = pricing.Calculate([offer], Now);
        Assert.Null(overseas.AppliedPromotionCode);
        Assert.Contains("UK", overseas.PromotionCodeMessage);
    }

    [Fact]
    public void An_item_code_cannot_raise_the_delivered_total_by_losing_automatic_free_delivery()
    {
        var basket = Basket("album", "ep", "live");
        basket.PromotionCode = "SAVE";
        var item = Discovery();
        item.Code = "SAVE";
        var delivery = FreeDelivery();
        delivery.MinimumSpend = 30m;
        var pricing = new BasketPricing(basket, Catalogue()) { Delivery = ("UK", 6m) };
        var quote = pricing.Calculate([item, delivery], Now);
        Assert.Equal(30m, quote.SubTotal);
        Assert.Equal(6m, quote.DeliveryDiscount.Amount);
        Assert.Null(quote.AppliedPromotionCode);
        Assert.Contains("automatic", quote.PromotionCodeMessage);

        pricing.Delivery = ("UK", 3m);
        quote = pricing.Calculate([item, delivery], Now);
        Assert.Equal(25m, quote.SubTotal);
        Assert.Null(quote.DeliveryDiscount);
        Assert.Equal("SAVE", quote.AppliedPromotionCode);
    }

    [Fact]
    public void Delivery_can_stack_with_an_item_code_but_only_one_offer_can_use_the_same_code()
    {
        var basket = Basket("album", "ep", "live");
        basket.PromotionCode = "SAVE";
        var item = Discovery();
        item.Code = "SAVE";
        var delivery = FreeDelivery();
        var pricing = new BasketPricing(basket, Catalogue()) { Delivery = ("UK", 6m) };
        var both = pricing.Calculate([item, delivery], Now);
        Assert.Equal(25m, both.SubTotal);
        Assert.Equal(6m, both.DeliveryDiscount.Amount);
        delivery.Code = "SAVE";
        var cheaper = pricing.Calculate([item, delivery], Now);
        Assert.Equal(30m, cheaper.SubTotal);
        Assert.Equal(6m, cheaper.DeliveryDiscount.Amount);
        pricing.Delivery = ("UK", 3m);
        var other = pricing.Calculate([item, delivery], Now);
        Assert.Equal(25m, other.SubTotal);
        Assert.Null(other.DeliveryDiscount);
    }

    [Theory]
    [InlineData("album", "ep", "live")]
    [InlineData("live", "album", "ep")]
    public void Discovery_automatically_discounts_the_best_reward_in_either_order(string a, string b, string c)
    {
        var pricing = new BasketPricing(Basket(a, b, c), Catalogue());

        var result = pricing.Calculate([Discovery()], Now);

        Assert.Equal(30m, result.OriginalSubTotal);
        Assert.Equal(5m, result.Discount);
        Assert.Equal(25m, result.SubTotal);
        var reward = Assert.Single(result.Items, item => item.Discount > 0);
        Assert.Equal("live", reward.Summary.MerchId);
        Assert.Equal("discovery", reward.PromotionId);
        Assert.Equal("Discover another artist", reward.PromotionName);
        Assert.Equal(10m, reward.OriginalUnitPrice);
        Assert.Equal(5m, reward.UnitPrice);
        Assert.Equal(30m, pricing.Calculate().SubTotal);
    }

    [Fact]
    public void Removing_the_qualifier_restores_the_full_price_and_qualifiers_alone_do_not_earn_a_reward()
    {
        var summary = Basket("album", "ep");
        var catalogue = Catalogue();
        var offer = Discovery();
        Assert.Equal(16m, new BasketPricing(summary, catalogue).Calculate([offer], Now).SubTotal);

        summary.Items.RemoveAt(0);

        Assert.Equal(8m, new BasketPricing(summary, catalogue).Calculate([offer], Now).SubTotal);
        Assert.Equal(24m, new BasketPricing(Basket("album", "album"), catalogue).Calculate([offer], Now).SubTotal);
    }

    [Fact]
    public void Best_combination_can_use_a_cheaper_reward_and_a_separate_sale()
    {
        var sale = new Promotion
        {
            Id = "sale",
            Enabled = true,
            Type = PromotionType.Sale,
            DiscountAmount = 40m,
            QualifyingProducts = [new() { MerchId = "live" }]
        };
        var pricing = new BasketPricing(Basket("album", "ep", "live"), Catalogue());

        var result = pricing.Calculate([sale, Discovery()], Now);

        Assert.Equal(8m, result.Discount);
        Assert.Equal(22m, result.SubTotal);
        Assert.Equal(4m, result.Items.Single(i => i.Summary.MerchId == "ep").Discount);
        Assert.Equal(4m, result.Items.Single(i => i.Summary.MerchId == "live").Discount);
    }

    [Fact]
    public void Reward_choices_quote_the_actual_increase_without_adding_items_or_exposing_other_codes()
    {
        var pair = Discovery();
        pair.Code = "PAIR";
        var sale = new Promotion
        {
            Id = "sale",
            Enabled = true,
            DiscountAmount = 25m,
            QualifyingProducts = [new() { MerchId = "album" }]
        };
        var basket = Basket("album");
        BasketDetails Quote() => new BasketPricing(basket, Catalogue()) { RewardChoiceLimit = 3 }
            .Calculate([pair, sale], Now);
        Assert.Empty(Quote().RewardChoices);
        basket.PromotionCode = "pair";
        var result = Quote();
        Assert.Equal(9m, result.SubTotal);
        Assert.Single(result.Items);
        Assert.Equal(2, result.RewardChoices.Count);
        var pick = Assert.Single(result.RewardChoices, c => c.Summary.MerchId == "live");
        Assert.Equal("Live", pick.DisplayName);
        Assert.Equal(5m, pick.UnitPrice);
        // The album loses its £3 sale discount when it qualifies for this better offer.
        Assert.Equal(8m, pick.SubTotalChange);
        basket.Items.Add(pick.Summary);
        Assert.Equal(result.SubTotal + pick.SubTotalChange, Quote().SubTotal);
        Assert.Empty(Quote().RewardChoices);
        basket.Items.RemoveAt(0);
        Assert.Empty(Quote().RewardChoices);
    }

    [Fact]
    public void Reward_choices_include_only_qualifying_variants_when_the_offer_beats_other_prices()
    {
        var catalogue = Catalogue();
        catalogue[1].Options = [new() { Id = "a", Name = "Amber" }, new() { Id = "b", Name = "Blue" }];
        var pair = Discovery();
        pair.RewardProducts = [new() { MerchId = "ep", OptionId = "b" }];
        pair.RequiredQuantity = 2;
        var basket = Basket("album");
        var sale = new Promotion
        {
            Id = "sale",
            Enabled = true,
            DiscountAmount = 25m,
            QualifyingProducts = [new() { MerchId = "ep" }]
        };
        BasketDetails Quote() => new BasketPricing(basket, catalogue) { RewardChoiceLimit = 3 }
            .Calculate([pair, sale], Now);
        Assert.Empty(Quote().RewardChoices);
        basket.Items.Add(new() { MerchId = "album" });
        var choice = Assert.Single(Quote().RewardChoices);
        Assert.Equal("b", choice.Summary.OptionId);
        Assert.Equal("EP (Blue)", choice.DisplayName);
        Assert.Equal(4m, choice.SubTotalChange);
        sale.DiscountAmount = 60m;
        Assert.Empty(Quote().RewardChoices);
        sale.Enabled = false;
        pair.EndsAt = Now;
        Assert.Empty(Quote().RewardChoices);
    }

    [Fact]
    public void Mix_and_match_choices_include_equal_price_variants_regardless_of_which_copy_is_discounted()
    {
        var catalogue = Catalogue();
        catalogue[0].Options = [new() { Id = "a", Name = "Amber" }, new() { Id = "b", Name = "Blue" }];
        var pair = Discovery();
        pair.DiscountAmount = 100m;
        pair.QualifyingProducts = pair.RewardProducts = [new() { MerchId = "album" }];
        var basket = Basket("album");
        basket.Items[0].OptionId = "b";

        var result = new BasketPricing(basket, catalogue) { RewardChoiceLimit = 3 }.Calculate([pair], Now);

        Assert.Equal(2, result.RewardChoices.Count);
        Assert.All(result.RewardChoices, pick => Assert.Equal(0m, pick.SubTotalChange));
    }

    [Fact]
    public void A_pair_code_explains_which_side_is_missing_even_when_an_unrelated_sale_applies()
    {
        var pair = Discovery();
        pair.Code = "PAIR";
        var sale = new Promotion
        {
            Id = "sale",
            Enabled = true,
            DiscountAmount = 10m,
            QualifyingProducts = [new() { WholeShop = true }]
        };
        var basket = Basket("album");
        basket.PromotionCode = "pair";
        BasketDetails Quote() => new BasketPricing(basket, Catalogue()).Calculate([pair, sale], Now);

        Assert.Contains("1 more reward item", Quote().PromotionCodeMessage);
        basket.Items.Add(new() { MerchId = "live" });
        Assert.Equal("PAIR", Quote().AppliedPromotionCode);
        Assert.Equal(5m, Quote().Discount);
        basket.Items.RemoveAt(0);
        Assert.Contains("1 more qualifying item", Quote().PromotionCodeMessage);

        // A single copy in both selections cannot serve as its own reward.
        pair.QualifyingProducts = pair.RewardProducts;
        Assert.Contains("1 more reward item", Quote().PromotionCodeMessage);
        pair.RewardQuantity = 2;
        Assert.Contains("2 more reward items", Quote().PromotionCodeMessage);
    }

    [Fact]
    public void One_qualifying_copy_cannot_unlock_two_competing_promotions()
    {
        var second = Discovery();
        second.Id = "second";
        second.RewardProducts = [new() { MerchId = "ep" }];
        second.DiscountAmount = 75m;
        var pricing = new BasketPricing(Basket("album", "ep", "live"), Catalogue());

        Assert.Equal(6m, pricing.Calculate([Discovery(), second], Now).Discount);
    }

    [Fact]
    public void Discounted_and_full_price_copies_retain_their_quantities_postage_and_downloads()
    {
        var pricing = new BasketPricing(Basket("album", "live", "live", "album"), Catalogue());
        var priced = pricing.Calculate([Discovery()], Now);
        var checkout = new CheckoutDetails(true) { Items = priced.Items };
        var profile = new PostageProfile
        {
            UnitedKingdom = new PostageRegion { Alone = 2m, WithOthers = 0.50m, TrackingSurcharge = 3m }
        };
        foreach (var item in pricing.Merchandise)
        {
            checkout.AddPostage(item, profile, "UK");
        }

        var copies = checkout.Items.Where(i => i.Summary.MerchId == "live").ToArray();
        Assert.Equal([5m, 10m], copies.Select(i => i.UnitPrice).Order());
        Assert.All(copies, i => Assert.Equal("live-codes", i.DownloadCodeId));
        Assert.Equal(4, checkout.Items.Sum(i => i.Quantity));
        Assert.Equal(3.50m, checkout.Postage);
        Assert.Equal(3m, checkout.SpecialDeliveryCost);
        Assert.Equal(45.50m, checkout.Total);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(null, 18)]
    public void Mix_and_match_pairs_discount_the_cheaper_unit_and_respect_the_order_limit(int? limit, int saving)
    {
        var offer = Discovery();
        offer.DiscountAmount = 100m;
        offer.MaximumUsesPerOrder = limit;
        offer.QualifyingProducts = offer.RewardProducts = [new() { Category = "Music", SubCategory = "CD" }];
        var pricing = new BasketPricing(Basket("ep", "album", "live", "ep"), Catalogue());

        var result = pricing.Calculate([offer], Now);

        Assert.Equal(saving, result.Discount);
        Assert.Equal(4, result.Items.Sum(line => line.Quantity));
        Assert.Equal(saving, result.Items.Where(line => line.UnitPrice == 0m).Sum(line => line.Discount));
    }

    [Fact]
    public void Repeated_multi_buy_offers_require_a_complete_group_for_each_reward()
    {
        var offer = Discovery();
        offer.RequiredQuantity = 2;
        offer.MaximumUsesPerOrder = null;
        var basket = Basket("album", "album", "album", "album", "album", "ep", "live", "live");

        var result = new BasketPricing(basket, Catalogue()).Calculate([offer], Now);

        Assert.Equal(10m, result.Discount);
        Assert.Equal(8, result.Items.Sum(item => item.Quantity));
        Assert.Equal(2, Assert.Single(result.Items, line => line.UnitDiscount == 5m).Quantity);
    }

    [Fact]
    public void Multiple_pairs_use_one_redemption_and_exhausted_offers_yield_to_the_next_best_price()
    {
        var pair = Discovery();
        pair.Code = "PAIR";
        pair.MaximumUsesPerOrder = 2;
        pair.MaximumTotalUses = 1;
        var summary = Basket("album", "album", "ep", "ep");
        summary.PromotionCode = pair.Code;
        var sale = new Promotion
        {
            Id = "sale",
            Enabled = true,
            DiscountAmount = 10m,
            QualifyingProducts = [new() { WholeShop = true }]
        };
        var pricing = new BasketPricing(summary, Catalogue()) { RewardChoiceLimit = 3 };
        BasketDetails Quote() => pricing.Calculate([pair, sale], Now);
        Assert.Equal(8m, Quote().Discount);
        Assert.Equal([pair.Id], Quote().GetLimitedPromotionIds());
        Assert.Equal(1, pair.RemainingUses);
        pair.ReservedUses = 1;
        Assert.Equal(4m, Quote().Discount);
        Assert.Empty(Quote().GetLimitedPromotionIds());
        Assert.Empty(Quote().RewardChoices);
        Assert.Contains("reserved", Quote().PromotionCodeMessage);
        pair.ReservedUses = 0;
        pair.RedeemedUses = 1;
        Assert.Contains("limit", Quote().PromotionCodeMessage);
        Assert.Null(Quote().AppliedPromotionCode);
        pair.MaximumTotalUses = 2;
        Assert.Equal(8m, Quote().Discount);
    }

    [Fact]
    public void Fixed_code_is_capped_once_on_eligible_merchandise_and_competes_with_automatic_savings()
    {
        var code = new Promotion
        {
            Id = "mail",
            Enabled = true,
            Code = "THANKYOU5",
            Type = PromotionType.MoneyOff,
            DiscountType = DiscountType.FixedAmount,
            DiscountAmount = 5m,
            MinimumSpend = 25m,
            QualifyingProducts = [new() { WholeShop = true }]
        };
        var summary = Basket("album", "live");
        summary.PromotionCode = " thankyou5 ";
        var below = new BasketPricing(summary, Catalogue()).Calculate([code], Now);
        Assert.Equal(0m, below.Discount);
        Assert.Null(below.AppliedPromotionCode);
        Assert.Contains("£3.00", below.PromotionCodeMessage);
        summary.Items.Add(new() { MerchId = "ep" });
        var pricing = new BasketPricing(summary, Catalogue());
        var applied = pricing.Calculate([code], Now);
        Assert.Equal(5m, applied.Discount);
        Assert.Equal("THANKYOU5", applied.AppliedPromotionCode);
        Assert.Contains("£5.00", applied.PromotionCodeMessage);
        var tied = pricing.Calculate([code, Discovery()], Now);
        Assert.Equal(5m, tied.Discount);
        Assert.Null(tied.AppliedPromotionCode);
        Assert.Contains("automatic", tied.PromotionCodeMessage);
        Assert.Equal("discovery", Assert.Single(tied.Items, i => i.Discount > 0).PromotionId);
        code.DiscountAmount = 50m;
        Assert.Equal(0m, pricing.Calculate([code], Now).SubTotal);
        summary.PromotionCode = "OTHER";
        Assert.Equal(30m, new BasketPricing(summary, Catalogue()).Calculate([code], Now).SubTotal);
    }

    [Fact]
    public void A_percentage_code_can_combine_with_a_sale_on_other_units_but_only_one_code_offer_wins()
    {
        var sale = new Promotion
        {
            Id = "album",
            Name = "Album sale",
            Enabled = true,
            DiscountAmount = 50m,
            QualifyingProducts = [new() { MerchId = "album" }]
        };
        var code = new Promotion
        {
            Id = "members",
            Enabled = true,
            Code = "MEMBERS",
            Type = PromotionType.MoneyOff,
            QualifyingProducts = [new() { MerchId = "live" }],
            DiscountAmount = 25m,
            RequiredQuantity = 2
        };
        var other = new Promotion
        {
            Id = "ep",
            Enabled = true,
            Code = "members",
            DiscountAmount = 10m,
            QualifyingProducts = [new() { MerchId = "ep" }]
        };
        var basket = Basket("album", "ep");
        basket.PromotionCode = " members ";
        var unrelated = new BasketPricing(basket, Catalogue()).Calculate([sale, code], Now);
        Assert.Contains("eligible", unrelated.PromotionCodeMessage);
        basket.Items.Add(new() { MerchId = "live" });
        var missing = new BasketPricing(basket, Catalogue()).Calculate([sale, code], Now);
        Assert.Contains("1 more", missing.PromotionCodeMessage);
        basket.Items.Add(new() { MerchId = "live" });
        var pricing = new BasketPricing(basket, Catalogue());
        var applied = pricing.Calculate([sale, code, other], Now);
        Assert.Equal(11m, applied.Discount);
        Assert.Equal("MEMBERS", applied.AppliedPromotionCode);
        Assert.Contains("£5.00", applied.PromotionCodeMessage);
        Assert.Null(Assert.Single(applied.Items, line => line.PromotionId == "album").PromotionCode);
        Assert.Equal("MEMBERS", Assert.Single(applied.Items, line => line.PromotionId == "members").PromotionCode);
        code.EndsAt = Now;
        var expired = pricing.Calculate([sale, code], Now);
        Assert.Equal(6m, expired.Discount);
        Assert.Null(expired.AppliedPromotionCode);
        Assert.Contains("invalid", expired.PromotionCodeMessage);
        basket.PromotionCode = null;
        Assert.Null(new BasketPricing(basket, Catalogue()).Calculate([code, other], Now).PromotionCodeMessage);
    }

    [Fact]
    public void Many_overlapping_sales_choose_one_price_per_copy_and_break_ties_by_id()
    {
        var catalogue = Catalogue();
        catalogue[0].FormatId = "disc";
        var offers = Enumerable.Range(1, 24).Select(i => new Promotion
        {
            Id = $"offer-{i}",
            Enabled = true,
            Type = PromotionType.Sale,
            DiscountAmount = Math.Min(20, i),
            QualifyingProducts = [new() { FormatId = "disc" }]
        }).ToList();
        var pricing = new BasketPricing(Basket(Enumerable.Repeat("album", 100).ToArray()), catalogue);

        var line = Assert.Single(pricing.Calculate(offers.AsEnumerable().Reverse(), Now).Items);

        Assert.Equal("offer-20", line.PromotionId);
        Assert.Equal(100, line.Quantity);
        Assert.Equal(240m, line.Discount);
        Assert.Equal(960m, line.RowPrice);
    }

    [Fact]
    public void Reward_can_cost_more_than_the_qualifier_when_the_selections_differ()
    {
        var offer = Discovery();
        offer.QualifyingProducts = [new() { MerchId = "ep" }];
        offer.RewardProducts = [new() { MerchId = "album" }];
        var pricing = new BasketPricing(Basket("ep", "album"), Catalogue());

        var quote = pricing.Calculate([offer], Now);

        Assert.Equal(6m, quote.Discount);
        Assert.Equal(14m, quote.SubTotal);
    }

    [Fact]
    public void An_item_in_both_selections_can_be_the_reward_if_a_different_item_qualifies()
    {
        var offer = Discovery();
        offer.QualifyingProducts = [new() { WholeShop = true }];
        offer.RewardProducts = [new() { MerchId = "album" }];

        var result = new BasketPricing(Basket("album", "ep"), Catalogue()).Calculate([offer], Now);

        Assert.Equal(6m, result.Discount);
        Assert.Equal(0m, new BasketPricing(Basket("album"), Catalogue()).Calculate([offer], Now).Discount);
    }

    [Fact]
    public void Scheduled_sale_targets_one_option_rounds_each_unit_and_excludes_the_end_time()
    {
        var print = new MerchItem
        {
            Id = "print",
            Price = "9.99",
            Name = "Print",
            Options = [new() { Id = "a", Name = "Amber" }, new() { Id = "b", Name = "Blue" }]
        };
        var summary = Basket("print", "print", "print");
        summary.Items[0].OptionId = summary.Items[1].OptionId = "a";
        summary.Items[2].OptionId = "b";
        var pricing = new BasketPricing(summary, [print]);
        var sale = new Promotion
        {
            Enabled = true,
            Id = "sale",
            StartsAt = Now,
            EndsAt = Now.AddDays(1),
            Type = PromotionType.Sale,
            DiscountAmount = 50m,
            QualifyingProducts = [new() { MerchId = "print", OptionId = "a" }]
        };

        var result = pricing.Calculate([sale], Now);

        Assert.Equal(10m, result.Discount);
        Assert.Equal(19.97m, result.SubTotal);
        Assert.Equal(0m, pricing.Calculate([sale], Now.AddDays(-1)).Discount);
        Assert.Equal(0m, pricing.Calculate([sale], Now.AddDays(1)).Discount);
        sale.Enabled = false;
        Assert.Equal(0m, pricing.Calculate([sale], Now).Discount);
    }

    [Fact]
    public void Stale_products_and_options_cannot_qualify_for_an_offer()
    {
        var summary = Basket("missing", "album", "ep");
        summary.Items[1].OptionId = "removed";
        var pricing = new BasketPricing(summary, Catalogue());

        Assert.True(pricing.HasUnavailableItems);
        Assert.Equal(8m, pricing.Calculate([Discovery()], Now).SubTotal);
        Assert.Equal("ep", Assert.Single(pricing.Merchandise).Id);
    }
}
