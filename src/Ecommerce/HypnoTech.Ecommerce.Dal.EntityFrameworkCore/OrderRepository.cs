using System;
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
    public sealed class OrderRepository : IOrderRepository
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
            var updated = await context.Set<Order>()
                .Where(order => order.PaymentId == completion.PaymentId && order.Status == "CREATED")
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(order => order.Status, "COMPLETE")
                    .SetProperty(order => order.PayerId, completion.PayerId)
                    .SetProperty(order => order.SaleId, completion.SaleId)
                    .SetProperty(order => order.SaleUrl, completion.SaleUrl)
                    .SetProperty(order => order.EmailAddress, completion.EmailAddress), cancellationToken);
            return updated == 0 ? null : await GetOrderAsync(completion.PaymentId, cancellationToken);
        }

        public async Task CancelOrderAsync(
            string paymentId,
            CancellationToken cancellationToken = default)
        {
            await using var context = await _factory.CreateDbContextAsync(cancellationToken);
            await context.Set<Order>()
                .Where(order => order.PaymentId == paymentId && order.Status == "CREATED")
                .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, "CANCELLED"),
                    cancellationToken);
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
