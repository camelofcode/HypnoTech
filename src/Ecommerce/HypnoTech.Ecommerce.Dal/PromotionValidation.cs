using System;
using System.Collections.Generic;
using System.Linq;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Dal
{
    public static class PromotionValidation
    {
        public static string PrepareForSave(Promotion promotion)
        {
            promotion.Name = promotion.Name?.Trim();
            promotion.Code = string.IsNullOrWhiteSpace(promotion.Code) ? null : promotion.Code.Trim();
            promotion.StartsAt = promotion.StartsAt?.ToUniversalTime();
            promotion.EndsAt = promotion.EndsAt?.ToUniversalTime();

            if (string.IsNullOrEmpty(promotion.Name))
            {
                return "Enter a promotion name.";
            }
            if (!Enum.IsDefined(promotion.Type) || !Enum.IsDefined(promotion.DiscountType))
            {
                return "Choose an offer and discount type.";
            }
            if (promotion.EndsAt <= promotion.StartsAt)
            {
                return "The end must be after the start.";
            }
            if (promotion.Type == PromotionType.FreeDelivery)
            {
                // Free standard postage applies once to the whole order.
                promotion.QualifyingProducts = [];
                promotion.RequiredQuantity = 1;
                promotion.MaximumUsesPerOrder = null;
                promotion.DiscountType = DiscountType.Percentage;
                promotion.DiscountAmount = 0;
            }
            else if (!ValidSelection(promotion.QualifyingProducts))
            {
                return "Choose at least one qualifying item.";
            }
            if (promotion.Type == PromotionType.BuyXGetY)
            {
                if (!ValidSelection(promotion.RewardProducts))
                {
                    return "Choose at least one reward item.";
                }
                if (promotion.RewardQuantity < 1)
                {
                    return "Enter a reward quantity of at least one.";
                }
            }
            else
            {
                promotion.RewardProducts = [];
                promotion.RewardQuantity = 1;
            }

            if (promotion.RequiredQuantity < 1 || promotion.MinimumSpend < 0 ||
                decimal.Round(promotion.MinimumSpend, 2) != promotion.MinimumSpend)
            {
                return "Enter a positive quantity and a non-negative minimum spend in pounds and pence.";
            }
            if (promotion.Type != PromotionType.FreeDelivery &&
                (promotion.DiscountAmount <= 0 || decimal.Round(promotion.DiscountAmount, 2) != promotion.DiscountAmount))
            {
                return "Enter a positive discount with up to two decimal places.";
            }
            if (promotion.DiscountType == DiscountType.Percentage && promotion.DiscountAmount > 100)
            {
                return "A percentage discount cannot exceed 100%.";
            }
            if (promotion.MaximumUsesPerOrder is <= 0 || promotion.MaximumTotalUses is <= 0)
            {
                return "Enter a positive limit or leave it blank.";
            }
            if (promotion.Type == PromotionType.Sale && promotion.MaximumUsesPerOrder < promotion.RequiredQuantity)
            {
                return "The sale limit must cover the minimum quantity.";
            }

            return null;
        }

        private static bool ValidSelection(List<PromotionProductSelection> selections) =>
            selections is { Count: > 0 } && selections.All(item =>
                item.WholeShop || !string.IsNullOrWhiteSpace(item.MerchId) ||
                !string.IsNullOrWhiteSpace(item.FormatId) || !string.IsNullOrWhiteSpace(item.Category));
    }
}
