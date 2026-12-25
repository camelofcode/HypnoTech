using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace HypnoTech.Ecommerce.Dal.MongoDb.Repositories
{
    public class PromotionRepository : BaseMongoRepository, IPromotionRepository
    {
        public PromotionRepository(IOptions<MongoOptions> config) : base(config, "promotions") { }

        public async Task<List<Promotion>> GetPromotionsAsync(CancellationToken cancellationToken = default)
        {
            var promotions = await GetAllAsync<Promotion>("name", cancellationToken: cancellationToken);
            return promotions.ToList();
        }

        public async Task<string> SavePromotionAsync(Promotion promotion, CancellationToken cancellationToken = default)
        {
            var error = PromotionValidation.PrepareForSave(promotion);
            if (error != null)
            {
                return error;
            }

            if (string.IsNullOrEmpty(promotion.Id))
            {
                promotion.Id = ObjectId.GenerateNewId().ToString();
                promotion.ReservedUses = promotion.RedeemedUses = 0;
                await Collection.InsertOneAsync(promotion.ToBsonDocument(), cancellationToken: cancellationToken);
            }
            else
            {
                // Keep current checkout reservations and counters even when the editor was already open.
                var changes = promotion.ToBsonDocument();
                changes.Remove("_id");
                changes.Remove("reservedUses");
                changes.Remove("redeemedUses");
                var result = await Collection.UpdateOneAsync(
                    new BsonDocument("_id", new ObjectId(promotion.Id)),
                    new BsonDocument("$set", changes), cancellationToken: cancellationToken);
                if (result.MatchedCount == 0)
                {
                    return "Promotion no longer exists.";
                }
            }
            return null;
        }

        public async Task RemovePromotionAsync(string id, CancellationToken cancellationToken = default)
        {
            await Collection.DeleteOneAsync(new BsonDocument("_id", new ObjectId(id)), cancellationToken);
        }
    }
}
