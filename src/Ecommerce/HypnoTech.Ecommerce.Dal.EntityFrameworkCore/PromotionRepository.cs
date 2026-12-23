using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Ecommerce.Dal.EntityFrameworkCore
{
    public sealed class PromotionRepository : IPromotionRepository
    {
        private readonly IHypnoTechDbContextFactory _factory;
        public PromotionRepository(IHypnoTechDbContextFactory factory) => _factory = factory;

        public async Task<List<Promotion>> GetPromotionsAsync(CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            return await context.Set<Promotion>().AsNoTracking().AsSplitQuery()
                .OrderBy(p => p.Name).ToListAsync(cancellationToken);
        }

        public async Task<string> SavePromotionAsync(Promotion promotion, CancellationToken cancellationToken = default)
        {
            var error = PromotionValidation.PrepareForSave(promotion);
            if (error != null)
            {
                return error;
            }

            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            if (string.IsNullOrEmpty(promotion.Id))
            {
                promotion.Id = Guid.NewGuid().ToString("N");
                promotion.ReservedUses = promotion.RedeemedUses = 0;
                context.Add(promotion);
            }
            else
            {
                var existing = await context.Set<Promotion>().AsSplitQuery()
                    .SingleOrDefaultAsync(p => p.Id == promotion.Id, cancellationToken);
                if (existing == null)
                {
                    return "Promotion no longer exists.";
                }
                var entry = context.Entry(existing);
                entry.CurrentValues.SetValues(promotion);
                // An admin edit must never overwrite a concurrent checkout.
                entry.Property(p => p.ReservedUses).IsModified = false;
                entry.Property(p => p.RedeemedUses).IsModified = false;
                existing.QualifyingProducts = promotion.QualifyingProducts;
                existing.RewardProducts = promotion.RewardProducts;
            }

            await context.SaveChangesAsync(cancellationToken);
            return null;
        }

        public async Task RemovePromotionAsync(string id, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await context.Set<Promotion>().Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        }
    }
}
