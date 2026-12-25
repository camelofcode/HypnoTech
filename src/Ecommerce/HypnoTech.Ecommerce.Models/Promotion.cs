using System;
using System.Collections.Generic;

namespace HypnoTech.Ecommerce.Models
{
    public enum PromotionType
    {
        Sale,
        MoneyOff,
        BuyXGetY,
        FreeDelivery
    }

    public enum DiscountType
    {
        Percentage,
        FixedAmount
    }

    public class Promotion
    {
        public string Id { get; set; }

        public string Name { get; set; }

        public bool Enabled { get; set; }

        public PromotionType Type { get; set; }

        // A blank code means the promotion applies automatically.
        public string Code { get; set; }

        public DateTimeOffset? StartsAt { get; set; }

        public DateTimeOffset? EndsAt { get; set; }

        public List<PromotionProductSelection> QualifyingProducts { get; set; } = [];

        public List<PromotionProductSelection> RewardProducts { get; set; } = [];

        public decimal MinimumSpend { get; set; }

        public int RequiredQuantity { get; set; } = 1;

        public int RewardQuantity { get; set; } = 1;

        public DiscountType DiscountType { get; set; }

        public decimal DiscountAmount { get; set; }

        public int? MaximumUsesPerOrder { get; set; }

        public int? MaximumTotalUses { get; set; }

        public int ReservedUses { get; set; }

        public int RedeemedUses { get; set; }

        public Promotion CopyForPreview() => (Promotion)MemberwiseClone();

        public int? RemainingUses => MaximumTotalUses is int limit
            ? Math.Max(0, limit - RedeemedUses - ReservedUses) : null;
    }
}
