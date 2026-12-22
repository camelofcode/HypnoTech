using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend.Models
{
    public record StripeWebhookResponse(bool Accepted, PaymentCompletion Completion = null);
}
