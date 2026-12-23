namespace HypnoTech.Ecommerce.Models.Basket
{
    // Choosing a reward can replace a sale on the qualifying purchase.
    public sealed record BasketReward(BasketItemSummary Summary, string DisplayName, string PromotionName,
        decimal UnitPrice, decimal SubTotalChange);
}
