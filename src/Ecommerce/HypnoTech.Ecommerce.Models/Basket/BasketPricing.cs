using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HypnoTech.Ecommerce.Models.Basket
{
    public sealed class BasketPricing
    {
        private readonly List<(BasketItemSummary Summary, MerchItem Product)> _units = [];
        private readonly string _promotionCode;
        private readonly Dictionary<string, MerchItem> _products;

        // Only the storefront basket requests suggestions. Payment quotes just price the submitted items.
        public int RewardChoiceLimit { get; init; }

        // Basket and admin previews have no confirmed destination or postage yet.
        public (string Region, decimal Postage)? Delivery { get; set; }

        // Postage still uses every physical unit in the original basket order.
        public IEnumerable<MerchItem> Merchandise => _units.Select(unit => unit.Product);

        public bool HasUnavailableItems { get; }

        public BasketPricing(BasketSummary summary, IEnumerable<MerchItem> catalogue)
        {
            _products = catalogue.ToDictionary(item => item.Id);
            _promotionCode = summary.PromotionCode?.Trim();

            foreach (var requested in summary.Items)
            {
                if (string.IsNullOrEmpty(requested?.MerchId) ||
                    !_products.TryGetValue(requested.MerchId, out var product) ||
                    (product.Options?.Count > 0
                        ? !product.Options.Any(option => option.Id == requested.OptionId)
                        : !string.IsNullOrEmpty(requested.OptionId)))
                {
                    HasUnavailableItems = true;
                    continue;
                }

                _units.Add((requested, product));
            }
        }

        public BasketDetails Calculate(IEnumerable<Promotion> promotions = null, DateTimeOffset? now = null)
        {
            var basket = BuildBasket();
            if (promotions == null)
            {
                return basket;
            }

            var at = now ?? DateTimeOffset.UtcNow;
            var active = promotions.Where(p => p.Enabled && (p.Type == PromotionType.FreeDelivery || p.DiscountAmount > 0) &&
                (p.StartsAt == null || p.StartsAt <= at) && (p.EndsAt == null || at < p.EndsAt)).ToArray();
            var automatic = active.Where(p => p.Type != PromotionType.FreeDelivery &&
                p.RemainingUses != 0 && string.IsNullOrWhiteSpace(p.Code)).ToArray();
            var matching = active.Where(p => !string.IsNullOrEmpty(_promotionCode) &&
                    string.Equals(p.Code?.Trim(), _promotionCode, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();

            var codes = matching.Where(p => p.Type != PromotionType.FreeDelivery && p.RemainingUses != 0).ToArray();
            var lines = basket.Items;
            basket.Items = BestPrice(lines, automatic, codes);
            var delivery = active.Where(p => p.Type == PromotionType.FreeDelivery && p.RemainingUses != 0 &&
                    (string.IsNullOrWhiteSpace(p.Code) || matching.Contains(p)))
                .OrderBy(p => p.MinimumSpend).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
            if (delivery.Length > 0 && lines.Count > 0)
            {
                ApplyDelivery(basket, lines, automatic, delivery);
            }
            if (!string.IsNullOrEmpty(_promotionCode) && basket.PromotionCodeMessage == null)
            {
                var saving = basket.DeliveryDiscount?.PromotionCode != null ? basket.DeliveryDiscount.Amount
                    : basket.Items.Where(item => !string.IsNullOrEmpty(item.PromotionCode)).Sum(item => item.Discount);
                basket.PromotionCodeMessage = saving > 0
                    ? $"Code applied. You save {Currency(saving)} with this code."
                    : ExplainUnusedCode(lines, matching, basket.Discount);
            }
            if (RewardChoiceLimit > 0 && lines.Count > 0)
            {
                basket.RewardChoices.AddRange(RewardChoices(basket, lines, automatic, codes).Take(RewardChoiceLimit));
            }
            return basket;
        }

        private void ApplyDelivery(BasketDetails basket, List<BasketItemDetails> lines,
            Promotion[] automatic, Promotion[] offers)
        {
            var automaticOffer = offers.FirstOrDefault(p => string.IsNullOrWhiteSpace(p.Code));
            var codeOffer = offers.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Code));
            if (Delivery is { Region: not "UK" } or { Postage: <= 0 })
            {
                if (codeOffer != null && basket.AppliedPromotionCode == null)
                {
                    basket.PromotionCodeMessage = Delivery.Value.Region != "UK"
                        ? "This code is for UK delivery only." : "Standard delivery is already free.";
                }
                return;
            }

            // A code can pay for goods or postage, never both. Compare the delivered totals
            // if an item code would also take the order below an automatic offer's threshold.
            if (basket.AppliedPromotionCode != null && Delivery.HasValue &&
                (automaticOffer == null || automaticOffer.MinimumSpend > basket.SubTotal))
            {
                var withoutCode = PromotionPricing.Apply(lines, automatic);
                var subtotal = withoutCode.Sum(i => i.RowPrice);
                if (subtotal >= offers[0].MinimumSpend && subtotal <= basket.SubTotal + Delivery.Value.Postage)
                {
                    basket.Items = withoutCode;
                    if (automaticOffer?.MinimumSpend <= subtotal)
                    {
                        basket.PromotionCodeMessage = "The automatic free delivery offer saves at least as much as this code.";
                    }
                }
            }

            var offer = automaticOffer;
            if (basket.AppliedPromotionCode == null && codeOffer != null &&
                (automaticOffer == null || basket.SubTotal < automaticOffer.MinimumSpend))
            {
                offer = codeOffer;
            }
            if (offer == null)
            {
                return;
            }

            var missing = offer.MinimumSpend - basket.SubTotal;
            var message = missing > 0 ? $"Spend {Currency(missing)} more for free UK standard delivery."
                : "Your basket qualifies for free UK standard delivery. Tracking costs extra.";
            if (missing <= 0 && Delivery.HasValue)
            {
                basket.DeliveryDiscount = new DeliveryDiscount
                {
                    PromotionId = offer.Id,
                    PromotionName = offer.Name,
                    PromotionCode = offer.Code,
                    Amount = Delivery.Value.Postage,
                    Limited = offer.MaximumTotalUses.HasValue
                };
                message = $"Free UK standard delivery. You save {Currency(Delivery.Value.Postage)}.";
            }

            if (offer.Code == null)
            {
                basket.DeliveryMessage = message;
                if (codeOffer != null && basket.AppliedPromotionCode == null && missing <= 0 &&
                    basket.PromotionCodeMessage == null)
                {
                    basket.PromotionCodeMessage = "Standard delivery is already free with an automatic offer.";
                }
            }
            else if (basket.DeliveryDiscount == null)
            {
                basket.PromotionCodeMessage = message;
            }
        }

        private BasketDetails BuildBasket()
        {
            var basket = new BasketDetails();
            foreach (var unit in _units)
            {
                basket.AddItem(unit.Summary, unit.Product);
            }
            return basket;
        }

        private static List<BasketItemDetails> BestPrice(List<BasketItemDetails> lines,
            Promotion[] automatic, Promotion[] codes)
        {
            // Overlapping promotions can share the same code. Only one may be redeemed.
            return codes.Length == 0 ? PromotionPricing.Apply(lines, automatic)
                : codes.Select(code => PromotionPricing.Apply(lines, automatic.Append(code)))
                    .MinBy(items => items.Sum(item => item.RowPrice));
        }

        private IEnumerable<BasketReward> RewardChoices(BasketDetails basket, List<BasketItemDetails> lines,
            Promotion[] automatic, Promotion[] codes)
        {
            var offers = automatic.Concat(codes).Where(p => p.Type == PromotionType.BuyXGetY &&
                CanCompleteGroup(basket, lines, p)).ToArray();
            if (offers.Length == 0)
            {
                yield break;
            }

            foreach (var product in _products.Values)
            {
                foreach (var optionId in (product.Options ?? []).Select(option => option.Id).DefaultIfEmpty())
                {
                    var matches = offers.Where(p => p.RewardProducts.Any(s => s.Matches(product, optionId))).ToArray();
                    if (matches.Length == 0)
                    {
                        continue;
                    }

                    // Reprice with one extra copy so competing sales, limits and codes still apply.
                    var choice = new BasketItemSummary { MerchId = product.Id, OptionId = optionId };
                    var preview = BuildBasket();
                    preview.AddItem(choice, product);
                    preview.Items = BestPrice(preview.Items, automatic, codes);
                    // For a mix-and-match pair the cheaper copy may already be in the basket.
                    var reward = preview.Items.Where(item => item.Summary.MerchId == product.Id &&
                            item.Summary.OptionId == optionId && matches.Any(p => p.Id == item.PromotionId &&
                                Allocated(preview, p) > Allocated(basket, p)))
                        .MaxBy(item => item.UnitDiscount);
                    if (reward != null && preview.Discount > basket.Discount)
                    {
                        yield return new BasketReward(choice, reward.DisplayName, reward.PromotionName,
                            reward.UnitPrice, preview.SubTotal - basket.SubTotal);
                    }
                }
            }
        }

        private static int Allocated(BasketDetails basket, Promotion offer) =>
            basket.Items.Where(i => i.PromotionId == offer.Id).Sum(i => i.Quantity);

        private static bool CanCompleteGroup(BasketDetails basket, List<BasketItemDetails> lines, Promotion offer)
        {
            var groupSize = (long)offer.RequiredQuantity + offer.RewardQuantity;
            var used = Allocated(basket, offer);
            if (used >= offer.MaximumUsesPerOrder * groupSize)
            {
                return false;
            }

            var qualifiers = PromotionPricing.QualifyingLines(lines, offer);
            var rewards = PromotionPricing.RewardLines(lines, offer);
            return qualifiers.Sum(i => i.Quantity) >= offer.RequiredQuantity &&
                qualifiers.Sum(i => i.RowPrice) >= offer.MinimumSpend &&
                qualifiers.Union(rewards).Sum(i => i.Quantity) + 1 >= used + groupSize;
        }

        private static string ExplainUnusedCode(List<BasketItemDetails> lines, Promotion[] codes, decimal discount)
        {
            if (codes.Length == 0)
            {
                return "This code is invalid or no longer available.";
            }
            var message = "There are no eligible items in your basket for this code.";
            foreach (var code in codes)
            {
                if (code.RemainingUses == 0)
                {
                    if (code.ReservedUses > 0 && code.RedeemedUses < code.MaximumTotalUses)
                    {
                        message = "All remaining uses of this code are reserved by other checkouts.";
                    }
                    else
                    {
                        message = "This code has reached its total use limit.";
                    }
                    continue;
                }
                if (code.Type == PromotionType.FreeDelivery)
                {
                    continue;
                }
                var eligible = PromotionPricing.QualifyingLines(lines, code);
                var pair = code.Type == PromotionType.BuyXGetY;
                if (eligible.Count == 0 && !pair)
                {
                    continue;
                }
                var missing = code.RequiredQuantity - eligible.Sum(line => line.Quantity);
                var spend = code.MinimumSpend - eligible.Sum(line => line.RowPrice);
                if (missing > 0)
                {
                    message = MissingItems(missing, pair ? "qualifying" : "eligible");
                }
                else if (spend > 0)
                {
                    message = $"Spend {Currency(spend)} more on eligible items to use this code.";
                }
                else
                {
                    if (pair)
                    {
                        var rewards = PromotionPricing.RewardLines(lines, code);
                        // Reserve distinct copies for the purchase when selections overlap.
                        var available = Math.Min(rewards.Sum(i => i.Quantity),
                            eligible.Union(rewards).Sum(i => i.Quantity) - code.RequiredQuantity);
                        if (available < code.RewardQuantity)
                        {
                            message = MissingItems(code.RewardQuantity - available, "reward");
                            continue;
                        }
                    }
                    return discount > 0
                        ? "The automatic offers already save you at least as much as this code."
                        : "This code does not reduce the price of these items.";
                }
            }
            return message;
        }

        private static string MissingItems(int missing, string kind) =>
            $"Add {missing} more {kind} {(missing == 1 ? "item" : "items")} to use this code.";

        private static string Currency(decimal amount) => amount.ToString("C", CultureInfo.GetCultureInfo("en-GB"));
    }
}
