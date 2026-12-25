using System.Globalization;

namespace HypnoTech.Ecommerce.Models
{
    public class OrderItem
    {
        public string Item { get; set; }

        public int Quantity { get; set; }

        // RowPrice is the price paid per copy, including on pre-promotion orders.
        public decimal RowPrice { get; set; }

        public decimal? UnitDiscount { get; set; }

        public decimal OriginalUnitPrice => RowPrice + (UnitDiscount ?? 0m);

        public string PromotionId { get; set; }

        public string PromotionName { get; set; }

        public string PromotionCode { get; set; }

        public string RowPriceDisplay => RowPrice.ToString("C", new CultureInfo("en-GB"));
    }
}
