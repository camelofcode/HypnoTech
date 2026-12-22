using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Frontend.Services.Interfaces
{
    public interface IPromotionService
    {
        Task<BasketDetails> CalculateAsync(BasketPricing pricing, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<BasketItemDetails>> GetProductPricesAsync(
            MerchItem product, CancellationToken cancellationToken = default);
    }
}
