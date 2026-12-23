using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Dal.Repositories
{
    public static class PromotionRepositoryExtensions
    {
        public static async Task<PromotionPreview> PreviewAsync(this IPromotionRepository repository,
            IMerchRepository merch, Promotion draft, List<BasketItemSummary> items, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var offer = draft.CopyForPreview();
            var error = PromotionValidation.PrepareForSave(offer);
            if (error != null)
            {
                return new PromotionPreview { Error = error };
            }

            var promotions = await repository.GetPromotionsAsync(cancellationToken);
            var saved = promotions.FirstOrDefault(p => p.Id == offer.Id);
            if (!string.IsNullOrEmpty(offer.Id) && saved == null)
            {
                return new PromotionPreview { Error = "Promotion no longer exists." };
            }

            // Try the draft now, keeping any uses already claimed at checkout.
            offer.Id = saved?.Id ?? "preview";
            offer.Enabled = true;
            offer.StartsAt = offer.EndsAt = null;
            offer.ReservedUses = saved?.ReservedUses ?? 0;
            offer.RedeemedUses = saved?.RedeemedUses ?? 0;

            var catalogue = await merch.GetMerchFlattenedAsync(cancellationToken);
            var pricing = new BasketPricing(new BasketSummary { Items = items, PromotionCode = offer.Code }, catalogue);
            if (pricing.HasUnavailableItems)
            {
                return new PromotionPreview { Error = "An item is no longer available. Clear the basket and try again." };
            }

            return new PromotionPreview
            {
                Basket = pricing.Calculate(promotions.Where(p => p.Id != offer.Id).Append(offer))
            };
        }
    }
}
