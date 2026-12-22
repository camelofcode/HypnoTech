namespace HypnoTech.Ecommerce.Models.Basket
{
    public class CheckoutSummary : BasketSummary
    {
        public bool SpecialDelivery { get; set; }

        public string CountryCode { get; set; }

        // Used only to detect a price change since the last quote.
        public decimal? ExpectedTotal { get; set; }
    }
}
