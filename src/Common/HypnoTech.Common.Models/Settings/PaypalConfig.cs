using System.Text.Json.Serialization;

namespace HypnoTech.Common.Models.Settings
{
    public class PaypalConfig
    {
        public string ApiClientId { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
        public string ApiClientSecret { get; set; }

        public bool HasApiClientSecret => !string.IsNullOrEmpty(ApiClientSecret);

        // Newtonsoft.Json reads seed data and writes downloadable CMS backups.
        public bool ShouldSerializeApiClientSecret() => false;

        public string ApiUrl { get; set; }

        public string SalesUrl { get; set; }

        public string PaymentCompleteUrl { get; set; }

        public string PaymentCancelledUrl { get; set; }

        public bool IsProduction { get; set; }
    }
}
