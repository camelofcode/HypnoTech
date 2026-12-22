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

        // Postage still uses every physical unit in the original basket order.
        public IEnumerable<MerchItem> Merchandise => _units.Select(unit => unit.Product);

        public bool HasUnavailableItems { get; }

        public BasketPricing(BasketSummary summary, IEnumerable<MerchItem> catalogue)
        {
            var products = catalogue.ToDictionary(item => item.Id);
            _promotionCode = summary.PromotionCode?.Trim();

            foreach (var requested in summary.Items)
            {
                if (string.IsNullOrEmpty(requested?.MerchId) ||
                    !products.TryGetValue(requested.MerchId, out var product) ||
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
            var basket = new BasketDetails();
            foreach (var unit in _units)
            {
                basket.AddItem(unit.Summary, unit.Product);
            }

            if (promotions != null)
            {
                var at = now ?? DateTimeOffset.UtcNow;
                var active = promotions.Where(p => p.Enabled && p.DiscountAmount > 0 &&
                    (p.StartsAt == null || p.StartsAt <= at) && (p.EndsAt == null || at < p.EndsAt)).ToArray();
                var automatic = active.Where(p => string.IsNullOrWhiteSpace(p.Code)).ToArray();
                if (string.IsNullOrEmpty(_promotionCode))
                {
                    basket.Items = PromotionPricing.Apply(basket.Items, automatic);
                }
                else
                {
                    var codes = active.Where(p => string.Equals(p.Code?.Trim(), _promotionCode,
                        StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
                    ApplyCode(basket, automatic, codes);
                }
            }
            return basket;
        }

        private static void ApplyCode(BasketDetails basket, Promotion[] automatic, Promotion[] codes)
        {
            if (codes.Length == 0)
            {
                basket.Items = PromotionPricing.Apply(basket.Items, automatic);
                basket.PromotionCodeMessage = "This code is invalid or no longer available.";
                return;
            }

            // Overlapping promotions can share the same code. Only one may be redeemed.
            var lines = basket.Items;
            basket.Items = codes.Select(code => PromotionPricing.Apply(lines, automatic.Append(code)))
                .MinBy(items => items.Sum(item => item.RowPrice));
            var saving = basket.Items.Where(item => !string.IsNullOrEmpty(item.PromotionCode)).Sum(item => item.Discount);
            basket.PromotionCodeMessage = saving > 0
                ? $"Code applied. You save {Currency(saving)} with this code."
                : ExplainUnusedCode(lines, codes, basket.Discount);
        }

        private static string ExplainUnusedCode(List<BasketItemDetails> lines, Promotion[] codes, decimal discount)
        {
            var message = "There are no eligible items in your basket for this code.";
            foreach (var code in codes)
            {
                var eligible = PromotionPricing.QualifyingLines(lines, code);
                if (eligible.Count == 0)
                {
                    continue;
                }
                var missing = code.RequiredQuantity - eligible.Sum(line => line.Quantity);
                var spend = code.MinimumSpend - eligible.Sum(line => line.RowPrice);
                if (missing > 0)
                {
                    message = $"Add {missing} more eligible {(missing == 1 ? "item" : "items")} to use this code.";
                }
                else if (spend > 0)
                {
                    message = $"Spend {Currency(spend)} more on eligible items to use this code.";
                }
                else
                {
                    return discount > 0
                        ? "The automatic offers already save you at least as much as this code."
                        : "This code does not reduce the price of these items.";
                }
            }
            return message;
        }

        private static string Currency(decimal amount) => amount.ToString("C", CultureInfo.GetCultureInfo("en-GB"));
    }
}
