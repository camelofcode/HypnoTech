using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dtos.Requests;
using HypnoTech.Common.Dtos.Responses;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Ecommerce.Dal.EntityFrameworkCore
{
    public sealed class OrderRepository : IPromotionOrderRepository
    {
        private readonly IHypnoTechDbContextFactory _factory;
        private readonly ICountryRepository _countries;

        public OrderRepository(
            IHypnoTechDbContextFactory factory,
            ICountryRepository countries)
        {
            _factory = factory;
            _countries = countries;
        }

        public async Task<bool> TryReservePromotionsAsync(string reservationId,
            IReadOnlyCollection<string> promotionIds, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            foreach (var id in promotionIds.Distinct().Order(StringComparer.Ordinal))
            {
                var claimed = await context.Set<Promotion>()
                    .Where(p => p.Id == id && p.Enabled && p.ReservedUses + p.RedeemedUses < p.MaximumTotalUses)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.ReservedUses, p => p.ReservedUses + 1),
                        cancellationToken);
                if (claimed == 0)
                {
                    return false; // Disposing the transaction rolls back any earlier claims.
                }
                context.Add(new PromotionReservation { ReservationId = reservationId, PromotionId = id });
            }
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        public async Task ReleasePromotionsAsync(string reservationId, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await SettleAsync(context, reservationId, false, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private static async Task SettleAsync(DbContext context, string reservationId, bool paid,
            CancellationToken cancellationToken)
        {
            if (reservationId == null)
            {
                return;
            }

            var reservations = context.Set<PromotionReservation>().Where(r => r.ReservationId == reservationId);
            var ids = await reservations.Select(r => r.PromotionId).ToListAsync(cancellationToken);
            if (ids.Count > 0 && await reservations.ExecuteDeleteAsync(cancellationToken) > 0)
            {
                var consumed = paid ? 1 : 0;
                await context.Set<Promotion>().Where(p => ids.Contains(p.Id))
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(p => p.ReservedUses, p => p.ReservedUses - 1)
                        .SetProperty(p => p.RedeemedUses, p => p.RedeemedUses + consumed), cancellationToken);
            }
        }

        public async Task<bool> TryBeginPayPalExecutionAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            return await context.Set<Order>()
                .Where(o => o.PaymentId == paymentId && o.Status == "CREATED" && o.PromotionReservationId != null)
                .ExecuteUpdateAsync(update => update.SetProperty(o => o.Status, "EXECUTING"), cancellationToken) == 1;
        }

        public async Task SaveOrderAsync(Order order, CancellationToken cancellationToken = default)
        {
            order.Address.Country = (await _countries.GetCountryByCodeAsync(
                order.Address.CountryCode,
                cancellationToken)).DisplayText;
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            context.Add(order);
            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<Order> CompleteOrderAsync(
            PaymentCompletion completion,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var updated = await context.Set<Order>()
                .Where(order => order.PaymentId == completion.PaymentId &&
                    (order.Status == "CREATED" || order.Status == "EXECUTING"))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(order => order.Status, "COMPLETE")
                    .SetProperty(order => order.PayerId, completion.PayerId)
                    .SetProperty(order => order.SaleId, completion.SaleId)
                    .SetProperty(order => order.SaleUrl, completion.SaleUrl)
                    .SetProperty(order => order.EmailAddress, completion.EmailAddress), cancellationToken);
            if (updated == 0)
            {
                return null;
            }
            var order = await context.Set<Order>().AsNoTracking()
                .SingleAsync(o => o.PaymentId == completion.PaymentId, cancellationToken);
            await SettleAsync(context, order.PromotionReservationId, true, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return order;
        }

        public async Task CancelOrderAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var pending = context.Set<Order>().Where(o => o.PaymentId == paymentId);
            var updated = await pending.Where(o => o.Status == "CREATED")
                .ExecuteUpdateAsync(setters => setters.SetProperty(o => o.Status, "CANCELLED"), cancellationToken);
            if (updated != 0)
            {
                var reservationId = await pending.Select(o => o.PromotionReservationId).SingleAsync(cancellationToken);
                await SettleAsync(context, reservationId, false, cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task<PagedListResponse<Order>> GetOrdersAsync(
            PagedRequest request,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            var query = context.Set<Order>().AsNoTracking()
                .Where(order => order.Status == "COMPLETE")
                .OrderByDescending(order => order.DateTime);
            var count = await query.CountAsync(cancellationToken);
            return new PagedListResponse<Order>
            {
                CurrentPage = request.Page,
                Items = await query.Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken),
                TotalPages = (int)Math.Ceiling(count / (decimal)request.PageSize)
            };
        }

        public async Task<Order> GetOrderAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            return await context.Set<Order>().AsNoTracking()
                .Include(order => order.Items)
                .SingleOrDefaultAsync(order => order.PaymentId == paymentId, cancellationToken);
        }

        public async Task<Order> MarkAsShippedAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            var order = await context.Set<Order>().Include(item => item.Items).SingleAsync(
                item => item.PaymentId == paymentId,
                cancellationToken);
            order.Status = "SHIPPED";
            await context.SaveChangesAsync(cancellationToken);
            return order;
        }
    }
}
