using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models.Basket;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public class BasketService : IBasketService
    {
        private readonly IMerchRepository _merchRepository;
        private readonly IPromotionService _promotions;

        public BasketService(IMerchRepository merchRepository, IPromotionService promotions)
            : this(merchRepository)
        {
            _promotions = promotions;
        }

        public BasketService(IMerchRepository merchRepository)
        {
            _merchRepository = merchRepository;
        }

        public async Task<BasketDetails> GetDetailsAsync(
            BasketSummary summary,
            CancellationToken cancellationToken = default)
        {
            var merchItems = await _merchRepository.GetMerchFlattenedAsync(cancellationToken);
            var pricing = new BasketPricing(summary, merchItems) { RewardChoiceLimit = 3 };
            return _promotions == null ? pricing.Calculate() : await _promotions.CalculateAsync(pricing, cancellationToken);
        }
    }
}
