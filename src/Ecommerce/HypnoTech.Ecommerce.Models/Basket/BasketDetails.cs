using System.Collections.Generic;
using System.Linq;

namespace HypnoTech.Ecommerce.Models.Basket
{
    public class BasketDetails
    {
        public List<BasketItemDetails> Items { get; set; }

        public decimal OriginalSubTotal => Items.Sum(item => item.OriginalUnitPrice * item.Quantity);

        public decimal Discount => Items.Sum(item => item.Discount);

        public decimal SubTotal => Items.Sum(p => p.RowPrice);

        public DeliveryDiscount DeliveryDiscount { get; set; }

        public string DeliveryMessage { get; set; }

        public string AppliedPromotionCode => DeliveryDiscount?.PromotionCode ?? Items.FirstOrDefault(item =>
            item.Discount > 0 && !string.IsNullOrEmpty(item.PromotionCode))?.PromotionCode;

        public string PromotionCodeMessage { get; set; }

        public string[] GetLimitedPromotionIds()
        {
            var ids = Items.Where(i => i.Limited && i.UnitDiscount > 0).Select(i => i.PromotionId);
            if (DeliveryDiscount is { Limited: true, Amount: > 0 })
            {
                ids = ids.Append(DeliveryDiscount.PromotionId);
            }
            return ids.Distinct().ToArray();
        }

        public List<BasketReward> RewardChoices { get; } = [];

        public List<string> DownloadCodeIds => Items.Where(p => !string.IsNullOrEmpty(p.DownloadCodeId)).Select(p => p.DownloadCodeId).ToList();

        public BasketDetails()
        {
            Items = new List<BasketItemDetails>();
        }

        public void AddItem(BasketItemSummary summary, MerchItem merchItem)
        {
            BasketItemDetails item = Items.FirstOrDefault(p => p.Summary.MerchId == summary.MerchId && p.Summary?.OptionId == summary?.OptionId);

            if (item == null)
            {
                Items.Add(new BasketItemDetails(merchItem, summary));
            }
            else
            {
                item.Quantity += 1;
            }
        }
    }
}
