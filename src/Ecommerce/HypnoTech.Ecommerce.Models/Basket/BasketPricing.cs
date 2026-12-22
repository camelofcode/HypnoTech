using System;
using System.Collections.Generic;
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
                    (p.StartsAt == null || p.StartsAt <= at) && (p.EndsAt == null || at < p.EndsAt) &&
                    (string.IsNullOrWhiteSpace(p.Code) || string.Equals(p.Code.Trim(), _promotionCode, StringComparison.OrdinalIgnoreCase)));
                basket.Items = PromotionPricing.Apply(basket.Items, active);
            }
            return basket;
        }
    }
}
