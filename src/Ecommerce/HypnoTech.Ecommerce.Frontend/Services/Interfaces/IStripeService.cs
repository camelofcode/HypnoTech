using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;

namespace HypnoTech.Ecommerce.Frontend.Services.Interfaces
{
    public interface IStripeService
    {
        Task<StripeCreateResponse> CreatePaymentAsync(CheckoutDetails details, PostageAddress address,
            StripeConfig config, CancellationToken cancellationToken = default);

        Task<StripeCreateResponse> ResumePaymentAsync(Order order, bool unchanged,
            StripeConfig config, CancellationToken cancellationToken = default) =>
            Task.FromResult(StripeCreateResponse.Invalid("Stripe checkout is unavailable."));

        Task<bool> CanRetryPaymentAsync(Order order, StripeConfig config,
            CancellationToken cancellationToken = default) => Task.FromResult(false);

        Task<StripeWebhookResponse> ProcessWebhookAsync(string body, string signature,
            StripeConfig config, CancellationToken cancellationToken = default);
    }
}
