namespace HypnoTech.Common.Models.Settings
{
    public class Config
    {
        public PaypalConfig Paypal { get; set; }

        public StripeConfig Stripe { get; set; }

        public EmailConfig Email { get; set; }

        public MainSiteConfig MainSite { get; set; }
    }
}
