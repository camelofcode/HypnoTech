using System;
using System.Linq;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dtos.Requests;
using HypnoTech.Common.Dtos.Responses;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Dal.MongoDb.Repositories
{
    public class OrderRepository : BaseMongoRepository, IOrderRepository
    {
        private readonly ICountryRepository _countryRepository;

        public OrderRepository(IOptions<MongoOptions> config, ICountryRepository countryRepository) : base(config, "orders")
        {
            _countryRepository = countryRepository;
        }

        public async Task SaveOrderAsync(Order order, CancellationToken cancellationToken = default)
        {
            order.Address.Country = (await _countryRepository.GetCountryByCodeAsync(
                order.Address.CountryCode,
                cancellationToken)).DisplayText;
            await Collection.InsertOneAsync(
                order.ToBsonDocument(),
                cancellationToken: cancellationToken);
        }

        public async Task<Order> CompleteOrderAsync(PaymentCompletion completion, CancellationToken cancellationToken = default)
        {
            var update = Builders<BsonDocument>.Update
                .Set("status", "COMPLETE")
                .Set("payerId", completion.PayerId)
                .Set("saleId", completion.SaleId)
                .Set("saleUrl", completion.SaleUrl)
                .Set("emailAddress", completion.EmailAddress);
            var document = await Collection.FindOneAndUpdateAsync(
                CreatedOrder(completion.PaymentId), update,
                new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After },
                cancellationToken);
            return document == null ? null : BsonSerializer.Deserialize<Order>(document);
        }

        public async Task CancelOrderAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            await Collection.UpdateOneAsync(
                CreatedOrder(paymentId), Builders<BsonDocument>.Update.Set("status", "CANCELLED"),
                cancellationToken: cancellationToken);
        }

        private static BsonDocument CreatedOrder(string paymentId) =>
            new BsonDocument { { "paymentId", paymentId }, { "status", "CREATED" } };

        public async Task<PagedListResponse<Order>> GetOrdersAsync(
            PagedRequest request,
            CancellationToken cancellationToken = default)
        {
            var search = new BsonDocument("status", "COMPLETE");
            var collection = Order(Collection.Find(search), "createdDate", true)
                .Skip(request.Skip)
                .Limit(request.PageSize);
            var documents = await collection.ToListAsync(cancellationToken);
            var count = await Collection.CountDocumentsAsync(
                search,
                cancellationToken: cancellationToken);

            return new PagedListResponse<Order>
            {
                CurrentPage = request.Page,
                Items = documents.Select(p => BsonSerializer.Deserialize<Order>(p)).ToList(),
                TotalPages = (int)Math.Ceiling(count / (decimal)request.PageSize)
            };
        }

        public Task<Order> GetOrderAsync(string paymentId, CancellationToken cancellationToken = default) =>
            GetOneAsync<Order>(new BsonDocument("paymentId", paymentId), cancellationToken);

        public async Task<Order> MarkAsShippedAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            var order = await GetOneAsync<Order>(
                new BsonDocument("paymentId", paymentId),
                cancellationToken);
            order.Status = "SHIPPED";
            await Collection.ReplaceOneAsync(
                new BsonDocument("paymentId", paymentId),
                order.ToBsonDocument(),
                cancellationToken: cancellationToken);
            return order;
        }
    }
}
