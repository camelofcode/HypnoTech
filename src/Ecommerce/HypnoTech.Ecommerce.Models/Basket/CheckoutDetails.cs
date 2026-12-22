using System;
using System.Collections.Generic;

namespace HypnoTech.Ecommerce.Models.Basket
{
    public class CheckoutDetails : BasketDetails
    {
        private readonly bool _specialDelivery;
        private readonly HashSet<string> _discountedTypes = new HashSet<string>();

        public decimal? TrackingSurcharge { get; private set; }

        public decimal SpecialDeliveryCost => Tracked ? TrackingSurcharge.Value : 0m;

        public bool Tracked => _specialDelivery && TrackingSurcharge.HasValue;

        public decimal Postage { get; set; }

        public decimal Total => SubTotal + SpecialDeliveryCost + Postage;

        public CheckoutDetails(bool specialDelivery)
        {
            _specialDelivery = specialDelivery;
        }

        public void AddItem(BasketItemSummary summary, MerchItem item, PostageProfile postage, string region)
        {
            base.AddItem(summary, item);
            AddPostage(item, postage, region);
        }

        public void AddPostage(MerchItem item, PostageProfile postage, string region)
        {
            var rates = region switch
            {
                "UK" => postage.UnitedKingdom,
                "EU" => postage.EuropeanUnion,
                "ROW1" => postage.RestOfWorld1,
                "ROW2" => postage.RestOfWorld2,
                "ROW3" => postage.RestOfWorld3,
                _ => null
            };

            // Tracking is per order and requires a rate for every item in the basket.
            if (_discountedTypes.Count == 0)
            {
                TrackingSurcharge = rates?.TrackingSurcharge;
            }
            else
            {
                TrackingSurcharge = TrackingSurcharge is decimal current && rates?.TrackingSurcharge is decimal next
                    ? Math.Max(current, next) : null;
            }

            var firstInCategory = _discountedTypes.Add(item.SubCategory);
            if (rates != null)
            {
                Postage += firstInCategory ? rates.Alone : rates.WithOthers;
            }
        }
    }
}
