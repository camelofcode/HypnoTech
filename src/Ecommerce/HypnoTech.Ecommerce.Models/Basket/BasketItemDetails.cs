using System.Linq;

namespace HypnoTech.Ecommerce.Models.Basket
{
    public class BasketItemDetails
    {
        internal MerchItem Product { get; }

        private readonly string _name;

        private readonly string _option;

        public string DisplayName => string.IsNullOrEmpty(_option) ? _name : $"{_name} ({_option})";

        public int Quantity { get; set; }

        public decimal RowPrice => UnitPrice * Quantity;

        public decimal OriginalUnitPrice { get; }

        public decimal UnitPrice => OriginalUnitPrice - UnitDiscount;

        public decimal UnitDiscount { get; }

        public decimal Discount => UnitDiscount * Quantity;

        internal bool Limited { get; }

        public string PromotionId { get; }

        public string PromotionName { get; }

        public string PromotionCode { get; }

        public BasketItemSummary Summary { get; set; }

        public string DownloadCodeId { get; set; }

        public BasketItemDetails()
        {

        }

        internal BasketItemDetails(BasketItemDetails line, int quantity, Promotion promotion, decimal unitDiscount)
        {
            Product = line.Product;
            Summary = line.Summary;
            _name = line._name;
            _option = line._option;
            DownloadCodeId = line.DownloadCodeId;
            OriginalUnitPrice = line.OriginalUnitPrice;
            Quantity = quantity;
            Limited = promotion?.MaximumTotalUses != null;
            PromotionId = promotion?.Id;
            PromotionName = promotion?.Name;
            PromotionCode = promotion?.Code?.Trim();
            UnitDiscount = unitDiscount;
        }

        public BasketItemDetails(MerchItem item, BasketItemSummary summary)
        {
            Product = item;
            Summary = summary;
            _name = item.Name;
            Quantity = 1;
            OriginalUnitPrice = decimal.Parse(item.Price);
            DownloadCodeId = item.DownloadCodeId;

            if (item.Options != null && item.Options.Any() && !string.IsNullOrEmpty(summary.OptionId))
            {
                _option = item.Options.First(p => p.Id == summary.OptionId).Name;
            }
        }
    }
}
