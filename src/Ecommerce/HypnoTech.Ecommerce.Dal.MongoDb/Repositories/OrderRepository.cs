using System;
using System.Collections.Generic;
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
    public class OrderRepository : BaseMongoRepository, IPromotionOrderRepository
    {
        private readonly ICountryRepository _countryRepository;

        public OrderRepository(IOptions<MongoOptions> config, ICountryRepository countryRepository) : base(config, "orders")
        {
            _countryRepository = countryRepository;
        }

        private IMongoCollection<BsonDocument> Promotions => Database.GetCollection<BsonDocument>("promotions");

        public async Task<bool> TryReservePromotionsAsync(string reservationId,
            IReadOnlyCollection<string> promotionIds, CancellationToken cancellationToken = default)
        {
            // The comparison and claim are one document update, including on standalone MongoDB.
            var used = new BsonDocument("$add", new BsonArray
            {
                new BsonDocument("$ifNull", new BsonArray { "$reservedUses", 0 }),
                new BsonDocument("$ifNull", new BsonArray { "$redeemedUses", 0 })
            });
            var update = Builders<BsonDocument>.Update
                .Push("reservationIds", reservationId).Inc("reservedUses", 1);
            var reserved = false;
            try
            {
                foreach (var id in promotionIds.Distinct().Order(StringComparer.Ordinal))
                {
                    var filter = new BsonDocument
                    {
                        { "_id", new ObjectId(id) },
                        { "enabled", true },
                        { "reservationIds", new BsonDocument("$ne", reservationId) },
                        { "$expr", new BsonDocument("$lt", new BsonArray { used, "$maximumTotalUses" }) }
                    };
                    var result = await Promotions.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
                    if (result.ModifiedCount == 0)
                    {
                        return false;
                    }
                }
                reserved = true;
                return true;
            }
            finally
            {
                if (!reserved)
                {
                    // A disconnected request still needs to unwind any earlier claims.
                    await ReleasePromotionsAsync(reservationId, CancellationToken.None);
                }
            }
        }

        public Task ReleasePromotionsAsync(string reservationId, CancellationToken cancellationToken = default) =>
            SettleAsync(reservationId, false, cancellationToken);

        private async Task SettleAsync(string reservationId, bool paid, CancellationToken cancellationToken)
        {
            if (reservationId == null)
            {
                return;
            }

            var update = Builders<BsonDocument>.Update.Pull("reservationIds", reservationId).Inc("reservedUses", -1);
            if (paid)
            {
                update = update.Inc("redeemedUses", 1);
            }
            await Promotions.UpdateManyAsync(new BsonDocument("reservationIds", reservationId), update,
                cancellationToken: cancellationToken);
        }

        public async Task<bool> TryBeginPayPalExecutionAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            var pending = CreatedOrder(paymentId);
            pending.Add("promotionReservationId", new BsonDocument("$ne", BsonNull.Value));
            var result = await Collection.UpdateOneAsync(pending,
                Builders<BsonDocument>.Update.Set("status", "EXECUTING"), cancellationToken: cancellationToken);
            return result.ModifiedCount == 1;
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
            var pending = Builders<BsonDocument>.Filter.Eq("paymentId", completion.PaymentId) &
                Builders<BsonDocument>.Filter.In("status", new[] { "CREATED", "EXECUTING" });
            var document = await Collection.FindOneAndUpdateAsync(
                pending, update,
                new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After },
                cancellationToken);
            if (document == null)
            {
                return null;
            }
            var order = BsonSerializer.Deserialize<Order>(document);
            await SettleAsync(order.PromotionReservationId, true, CancellationToken.None);
            return order;
        }

        public async Task CancelOrderAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            var document = await Collection.FindOneAndUpdateAsync(
                CreatedOrder(paymentId), Builders<BsonDocument>.Update.Set("status", "CANCELLED"),
                cancellationToken: cancellationToken);
            if (document != null && document.TryGetValue("promotionReservationId", out var id))
            {
                await ReleasePromotionsAsync(id.AsString, CancellationToken.None);
            }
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
