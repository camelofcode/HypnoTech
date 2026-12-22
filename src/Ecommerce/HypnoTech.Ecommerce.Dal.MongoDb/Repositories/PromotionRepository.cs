using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;
using MongoDB.Bson;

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
                await Collection.InsertOneAsync(promotion.ToBsonDocument(), cancellationToken: cancellationToken);
            }
            else
            {
                var result = await Collection.ReplaceOneAsync(
                    new BsonDocument("_id", new ObjectId(promotion.Id)),
                    promotion.ToBsonDocument(), cancellationToken: cancellationToken);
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
