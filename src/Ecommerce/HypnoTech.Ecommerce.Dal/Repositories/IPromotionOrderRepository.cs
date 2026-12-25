using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Dal.Repositories
{
    // Existing order repositories can continue to handle orders without limited promotions.
    public interface IPromotionOrderRepository : IOrderRepository
    {
        Task<bool> TryReservePromotionsAsync(string reservationId, IReadOnlyCollection<string> promotionIds,
            CancellationToken cancellationToken = default);

        Task ReleasePromotionsAsync(string reservationId, CancellationToken cancellationToken = default);

        Task<bool> TryBeginPayPalExecutionAsync(string paymentId, CancellationToken cancellationToken = default);
    }
}
