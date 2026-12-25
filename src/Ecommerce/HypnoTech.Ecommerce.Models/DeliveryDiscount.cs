using System.Globalization;

namespace HypnoTech.Ecommerce.Models
{
    public class DeliveryDiscount
    {
        public string PromotionId { get; set; }
        public string PromotionName { get; set; }
        public string PromotionCode { get; set; }
        public decimal Amount { get; set; }
        public string AmountDisplay => Amount.ToString("C", CultureInfo.GetCultureInfo("en-GB"));

        internal bool Limited { get; init; }
    }
}
