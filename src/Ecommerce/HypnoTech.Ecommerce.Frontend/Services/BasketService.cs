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

        public BasketService(IMerchRepository merchRepository)
        {
            _merchRepository = merchRepository;
        }

        public async Task<BasketDetails> GetDetailsAsync(
            BasketSummary summary,
            CancellationToken cancellationToken = default)
        {
            var merchItems = await _merchRepository.GetMerchFlattenedAsync(cancellationToken);
            return new BasketPricing(summary, merchItems).Calculate();
        }
    }
}
