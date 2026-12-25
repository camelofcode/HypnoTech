using System;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using Microsoft.Extensions.Configuration;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public class CheckoutConfiguration(IConfigAdminRepository repository, IConfiguration configuration)
    {
        public virtual Task<Config> GetAsync(CancellationToken cancellationToken = default) =>
            repository.GetAdminConfigAsync(configuration, cancellationToken);

        public static bool PaypalEnabled(PaypalConfig paypal) =>
            paypal is { HasApiClientSecret: true } &&
            !string.IsNullOrWhiteSpace(paypal.ApiClientId) &&
            !string.IsNullOrWhiteSpace(paypal.PaymentCompleteUrl) &&
            !string.IsNullOrWhiteSpace(paypal.PaymentCancelledUrl);

        public static bool StripeEnabled(StripeConfig stripe)
        {
            if (stripe is not { Enabled: true, HasSecretKey: true, HasWebhookSecret: true } ||
                string.IsNullOrWhiteSpace(stripe.PublishableKey))
            {
                return false;
            }

            var mode = stripe.IsProduction ? "live" : "test";
            return stripe.PublishableKey.StartsWith($"pk_{mode}_", StringComparison.Ordinal) &&
                (stripe.SecretKey.StartsWith($"sk_{mode}_", StringComparison.Ordinal) ||
                 stripe.SecretKey.StartsWith($"rk_{mode}_", StringComparison.Ordinal));
        }
    }
}
