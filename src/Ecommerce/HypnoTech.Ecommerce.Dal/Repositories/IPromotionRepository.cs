using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Dal.Repositories
{
    public interface IPromotionRepository
    {
        Task<List<Promotion>> GetPromotionsAsync(CancellationToken cancellationToken = default);
        Task<string> SavePromotionAsync(Promotion promotion, CancellationToken cancellationToken = default);
        Task RemovePromotionAsync(string id, CancellationToken cancellationToken = default);
    }
}
