using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Frontend.Services.Interfaces
{
    public interface ICheckoutService
    {
        Task<CheckoutViewModel> GetCheckoutAsync(CancellationToken cancellationToken = default);
        Task<CheckoutViewModel> GetCheckoutAsync(string retrySessionId, CancellationToken cancellationToken = default) =>
            GetCheckoutAsync(cancellationToken);
        Task<CheckoutDetails> GetCheckoutDetailsAsync(CheckoutSummary summary, CancellationToken cancellationToken = default);
        Task<PaypalCreateResponse> PayAsync(CheckoutSummary summary, PostageAddress address, CancellationToken cancellationToken = default);
        Task<StripeCreateResponse> PayWithStripeAsync(CheckoutSummary summary, PostageAddress address,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(StripeCreateResponse.Invalid("Stripe checkout is unavailable."));
        Task<bool> StripeWebhookAsync(string body, string signature,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
        Task<string> GetStripeOrderStatusAsync(string sessionId,
            CancellationToken cancellationToken = default) => Task.FromResult<string>(null);
        async Task<StripeReturnResponse> GetStripeReturnAsync(string sessionId,
            CancellationToken cancellationToken = default) =>
            new(await GetStripeOrderStatusAsync(sessionId, cancellationToken));
        Task<PaypalExecuteResponse> CompleteAsync(string paymentId, string payerId, CancellationToken cancellationToken = default);
        Task CancelAsync(string paymentId, CancellationToken cancellationToken = default);
    }
}
