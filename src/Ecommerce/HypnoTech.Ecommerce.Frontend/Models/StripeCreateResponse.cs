using System.Text.Json.Serialization;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend.Models
{
    public class StripeCreateResponse
    {
        public string Status { get; init; }
        public string ClientSecret { get; init; }
        public string PublishableKey { get; init; }
        public string ValidationMessage { get; init; }

        [JsonIgnore]
        [Newtonsoft.Json.JsonIgnore]
        public Order Order { get; init; }

        public static StripeCreateResponse Invalid(string message) =>
            new StripeCreateResponse { Status = "INVALID", ValidationMessage = message };
    }
}
