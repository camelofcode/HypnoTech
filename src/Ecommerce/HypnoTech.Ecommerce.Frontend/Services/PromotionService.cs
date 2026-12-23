using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.Extensions.Options;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public class PromotionService(IOptions<ECommerceOptions> options, IPromotionRepository repository = null)
        : IPromotionService
    {
        private Promotion[] _catalogueSales;
        private readonly PendingStripeCheckout _pending;

        public PromotionService(IOptions<ECommerceOptions> options, IPromotionRepository repository,
            PendingStripeCheckout pending) : this(options, repository)
        {
            _pending = pending;
        }

        public async Task<BasketDetails> CalculateAsync(BasketPricing pricing, CancellationToken cancellationToken = default)
        {
            if (!pricing.Merchandise.Any())
            {
                return pricing.Calculate();
            }
            return pricing.Calculate(await GetPromotionsAsync(cancellationToken));
        }

        public async Task<IReadOnlyList<BasketItemDetails>> GetProductPricesAsync(
            MerchItem product, CancellationToken cancellationToken = default)
        {
            // Share the catalogue query across cards in this request. Each variant is a separate
            // one-item basket, so other variants cannot accidentally satisfy a quantity threshold.
            _catalogueSales ??= (await GetPromotionsAsync(cancellationToken))
                .Where(p => p.Type == PromotionType.Sale && string.IsNullOrWhiteSpace(p.Code)).ToArray();
            var optionIds = (product.Options ?? []).Select(option => option.Id).DefaultIfEmpty();
            var prices = new List<BasketItemDetails>();
            foreach (var optionId in optionIds)
            {
                var summary = new BasketSummary { Items = [new() { MerchId = product.Id, OptionId = optionId }] };
                var pricing = new BasketPricing(summary, [product]);
                prices.Add(pricing.Calculate(_catalogueSales).Items.Single());
            }
            return prices;
        }

        private async Task<Promotion[]> GetPromotionsAsync(CancellationToken cancellationToken)
        {
            if (!options.Value.PromotionsEnabled)
            {
                return [];
            }
            if (repository == null)
            {
                throw new InvalidOperationException("Promotions require an IPromotionRepository.");
            }

            var promotions = (await repository.GetPromotionsAsync(cancellationToken)).ToArray();
            if (_pending != null)
            {
                // The current checkout already holds one use. Only adjust its copy for pricing.
                var reserved = await _pending.GetReservedPromotionsAsync(cancellationToken);
                for (var i = 0; i < promotions.Length; i++)
                {
                    if (promotions[i].ReservedUses > 0 && reserved.Contains(promotions[i].Id))
                    {
                        promotions[i] = promotions[i].CopyForPreview();
                        promotions[i].ReservedUses--;
                    }
                }
            }
            return promotions;
        }
    }
}
