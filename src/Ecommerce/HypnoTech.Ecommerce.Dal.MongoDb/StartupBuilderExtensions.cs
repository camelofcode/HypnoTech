using System;
using HypnoTech.Common.Extensions;
using HypnoTech.Common.Models;
using HypnoTech.Ecommerce.Models;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Serializers;

namespace HypnoTech.Ecommerce.Dal.MongoDb
{
    public static class StartupBuilderExtensions
    {
        public static void UseMongoDbForEcommerce(this IServiceCollection services, IConfiguration configuration)
        {
            if (configuration.GetSection("Mongo").Get<MongoOptions>() != null)
            {
                services.Configure<MongoOptions>(configuration.GetSection("Mongo"));

                services.AddPublicImplementedInterfaces(
                    typeof(StartupBuilderExtensions).Assembly,
                    type => type.Name.EndsWith("Repository", StringComparison.Ordinal));

                Map();
            }
        }

        private static void Map()
        {
            BsonClassMapRegistration.RegisterIfNeeded<PostageProfile>(cm =>
            {
                cm.MapMember(c => c.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.UnitedKingdom).SetElementName("uk");
                cm.MapMember(c => c.EuropeanUnion).SetElementName("eu");
                cm.MapMember(c => c.RestOfWorld1).SetElementName("row1");
                cm.MapMember(c => c.RestOfWorld2).SetElementName("row2");
                cm.MapMember(c => c.RestOfWorld3).SetElementName("row3");
            });

            BsonClassMapRegistration.RegisterIfNeeded<PostageRegion>(cm =>
            {
                cm.MapMember(c => c.Alone).SetElementName("alone").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.WithOthers).SetElementName("withOthers").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.TrackingSurcharge).SetElementName("trackingSurcharge").SetIgnoreIfNull(true)
                    .SetSerializer(new NullableSerializer<decimal>(new DecimalSerializer(BsonType.Decimal128)));
            });

            BsonClassMapRegistration.RegisterIfNeeded<Promotion>(cm =>
            {
                cm.MapMember(p => p.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(p => p.Name).SetElementName("name");
                cm.MapMember(p => p.Enabled).SetElementName("enabled");
                cm.MapMember(p => p.Type).SetElementName("type");
                cm.MapMember(p => p.Code).SetElementName("code");
                cm.MapMember(p => p.StartsAt).SetElementName("startsAt")
                    .SetSerializer(new NullableSerializer<DateTimeOffset>(new DateTimeOffsetSerializer(BsonType.DateTime)));
                cm.MapMember(p => p.EndsAt).SetElementName("endsAt")
                    .SetSerializer(new NullableSerializer<DateTimeOffset>(new DateTimeOffsetSerializer(BsonType.DateTime)));
                cm.MapMember(p => p.QualifyingProducts).SetElementName("qualifyingProducts");
                cm.MapMember(p => p.RewardProducts).SetElementName("rewardProducts");
                cm.MapMember(p => p.MinimumSpend).SetElementName("minimumSpend").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(p => p.RequiredQuantity).SetElementName("requiredQuantity");
                cm.MapMember(p => p.RewardQuantity).SetElementName("rewardQuantity");
                cm.MapMember(p => p.DiscountType).SetElementName("discountType");
                cm.MapMember(p => p.DiscountAmount).SetElementName("discountAmount").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(p => p.MaximumUsesPerOrder).SetElementName("maximumUsesPerOrder");
                cm.MapMember(p => p.MaximumTotalUses).SetElementName("maximumTotalUses");
                cm.MapMember(p => p.ReservedUses).SetElementName("reservedUses");
                cm.MapMember(p => p.RedeemedUses).SetElementName("redeemedUses");
                // The repository owns the reservation IDs. They never enter an admin edit.
                cm.SetIgnoreExtraElements(true);
            });

            BsonClassMapRegistration.RegisterIfNeeded<PromotionProductSelection>(cm =>
            {
                cm.MapMember(p => p.WholeShop).SetElementName("wholeShop");
                cm.MapMember(p => p.Category).SetElementName("category");
                cm.MapMember(p => p.SubCategory).SetElementName("subcategory");
                cm.MapMember(p => p.FormatId).SetElementName("formatId");
                cm.MapMember(p => p.MerchId).SetElementName("merchId");
                cm.MapMember(p => p.OptionId).SetElementName("optionId");
            });

            BsonClassMapRegistration.RegisterIfNeeded<DownloadCodeCollection>(cm =>
            {
                cm.MapMember(c => c.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.RedemptionUrl).SetElementName("redemptionUrl");
                cm.MapMember(c => c.Codes).SetElementName("codes");
            });

            BsonClassMapRegistration.RegisterIfNeeded<DownloadCode>(cm =>
            {
                cm.MapMember(c => c.Code).SetElementName("code");
                cm.MapMember(c => c.AssignedTo).SetElementName("assignedto");
            });

            BsonClassMapRegistration.RegisterIfNeeded<DeliveryDiscount>(cm =>
            {
                cm.MapMember(d => d.PromotionId).SetElementName("promotionId");
                cm.MapMember(d => d.PromotionName).SetElementName("promotionName");
                cm.MapMember(d => d.PromotionCode).SetElementName("promotionCode").SetIgnoreIfNull(true);
                cm.MapMember(d => d.Amount).SetElementName("amount").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
            });

            BsonClassMapRegistration.RegisterIfNeeded<Order>(cm =>
            {
                cm.MapMember(c => c.DateTime).SetElementName("createdDate").SetSerializer(new DateTimeSerializer(BsonType.DateTime));
                cm.MapMember(c => c.PaymentId).SetElementName("paymentId");
                cm.MapMember(c => c.PromotionReservationId).SetElementName("promotionReservationId").SetIgnoreIfNull(true);
                cm.MapMember(c => c.SaleId).SetElementName("saleId");
                cm.MapMember(c => c.SaleUrl).SetElementName("saleUrl");
                cm.MapMember(c => c.PayerId).SetElementName("payerId");
                cm.MapMember(c => c.Status).SetElementName("status");
                cm.MapMember(c => c.Tracked).SetElementName("tracked").SetSerializer(new BooleanSerializer(BsonType.Boolean));
                cm.MapMember(c => c.TrackingSurcharge).SetElementName("trackingSurcharge").SetIgnoreIfNull(true)
                    .SetSerializer(new NullableSerializer<decimal>(new DecimalSerializer(BsonType.Decimal128)));
                cm.MapMember(c => c.DeliveryDiscount).SetElementName("deliveryDiscount").SetIgnoreIfNull(true);
                cm.MapMember(c => c.Postage).SetElementName("postage").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.Total).SetElementName("total").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.SubTotal).SetElementName("subTotal").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.EmailAddress).SetElementName("emailAddress");
                cm.MapMember(c => c.Items).SetElementName("items");
                cm.MapMember(c => c.Address).SetElementName("address");
                cm.MapMember(c => c.DownloadCodeIds).SetElementName("downloadCodeIds");
            });

            BsonClassMapRegistration.RegisterIfNeeded<OrderItem>(cm =>
            {
                cm.MapMember(c => c.Item).SetElementName("item");
                cm.MapMember(c => c.Quantity).SetElementName("quantity").SetSerializer(new Int32Serializer(BsonType.Int32));
                cm.MapMember(c => c.RowPrice).SetElementName("rowPrice").SetSerializer(new DecimalSerializer(BsonType.Decimal128));
                cm.MapMember(c => c.UnitDiscount).SetElementName("unitDiscount").SetIgnoreIfNull(true)
                    .SetSerializer(new NullableSerializer<decimal>(new DecimalSerializer(BsonType.Decimal128)));
                cm.MapMember(c => c.PromotionId).SetElementName("promotionId").SetIgnoreIfNull(true);
                cm.MapMember(c => c.PromotionName).SetElementName("promotionName").SetIgnoreIfNull(true);
                cm.MapMember(c => c.PromotionCode).SetElementName("promotionCode").SetIgnoreIfNull(true);
            });

            BsonClassMapRegistration.RegisterIfNeeded<PostageAddress>(cm =>
            {
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.Address1).SetElementName("address1");
                cm.MapMember(c => c.Address2).SetElementName("address2");
                cm.MapMember(c => c.Town).SetElementName("town");
                cm.MapMember(c => c.CountryCode).SetElementName("countryCode");
                cm.MapMember(c => c.Country).SetElementName("country");
                cm.MapMember(c => c.PostalCode).SetElementName("postalCode");
                cm.MapMember(c => c.Region).SetElementName("region");
            });

            BsonClassMapRegistration.RegisterIfNeeded<MerchItem>(cm =>
            {
                cm.MapMember(c => c.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.ImagePath).SetElementName("imagePath");
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.Description).SetElementName("description");
                cm.MapMember(c => c.Category).SetElementName("category");
                cm.MapMember(c => c.SubCategory).SetElementName("subcategory");
                cm.MapMember(c => c.Price).SetElementName("price");
                cm.MapMember(c => c.FormatId).SetElementName("formatId").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.PostageProfile).SetElementName("postageprofile");
                cm.MapMember(c => c.Options).SetElementName("options");
                cm.MapMember(c => c.DownloadCodeId).SetElementName("downloadCodeId");
                cm.MapMember(c => c.Slug).SetElementName("slug");
            });

            BsonClassMapRegistration.RegisterIfNeeded<MerchCategoryType>(cm =>
            {
                cm.MapMember(c => c.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.Order).SetElementName("order");
                cm.MapMember(c => c.SubcategoryTypes).SetElementName("subcategorytypes");
            });

            BsonClassMapRegistration.RegisterIfNeeded<MerchSubcategoryType>(cm =>
            {
                cm.MapMember(c => c.Name).SetElementName("name");
                cm.MapMember(c => c.Order).SetElementName("order");
            });

            BsonClassMapRegistration.RegisterIfNeeded<MerchOption>(cm =>
            {
                cm.MapMember(c => c.Id).SetElementName("_id").SetSerializer(new StringSerializer(BsonType.ObjectId));
                cm.MapMember(c => c.Name).SetElementName("name");
            });

            ModelRegistry.Register(typeof(MerchItem), "merches", "Merch");
            ModelRegistry.Register(typeof(MerchCategoryType), "merchcategorytypes", "Merch Categories");
            ModelRegistry.Register(typeof(PostageProfile), "postageprofiles", "Postage Profiles");
            ModelRegistry.Register(typeof(Promotion), "promotions", "Promotions");
            ModelRegistry.Register(typeof(DownloadCodeCollection), "downloadcodes", "Download Codes");
        }
    }
}
