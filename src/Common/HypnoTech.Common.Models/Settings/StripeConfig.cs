using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace HypnoTech.Common.Models.Settings
{
    public sealed class StripeConfig
    {
        public bool Enabled { get; set; }

        public bool IsProduction { get; set; }

        [RegularExpression(@"pk_(test|live)_\S+")]
        public string PublishableKey { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
        [RegularExpression(@"[sr]k_(test|live)_\S+")]
        public string SecretKey { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWriting)]
        [RegularExpression(@"whsec_\S+")]
        public string WebhookSecret { get; set; }

        public string ReturnUrl { get; set; }

        [RegularExpression("[a-zA-Z]{3}")]
        public string Currency { get; set; }

        [RegularExpression(@"[A-Za-z]{2}(,\s*[A-Za-z]{2})*")]
        public string AllowedShippingCountries { get; set; }

        public bool HasSecretKey => !string.IsNullOrEmpty(SecretKey);
        public bool HasWebhookSecret => !string.IsNullOrEmpty(WebhookSecret);

        // Newtonsoft.Json reads seed data and writes downloadable CMS backups.
        public bool ShouldSerializeSecretKey() => false;
        public bool ShouldSerializeWebhookSecret() => false;
    }
}
