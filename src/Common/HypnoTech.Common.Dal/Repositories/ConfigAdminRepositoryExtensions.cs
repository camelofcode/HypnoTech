using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Models.Settings;
using Microsoft.Extensions.Configuration;

namespace HypnoTech.Common.Dal.Repositories
{
    public static class ConfigAdminRepositoryExtensions
    {
        public static async Task<Config> GetAdminConfigAsync(
            this IConfigAdminRepository repository,
            IConfiguration configuration,
            CancellationToken cancellationToken = default)
        {
            var current = await repository.GetConfigAsync(cancellationToken);
            var providers = GetProviders(configuration);
            return new Config
            {
                Email = current?.Email ?? new EmailConfig(),
                MainSite = current?.MainSite ?? new MainSiteConfig(),
                Paypal = providers.Paypal ? current?.Paypal ?? new PaypalConfig() : null,
                Stripe = providers.Stripe ? current?.Stripe ?? new StripeConfig() : null
            };
        }

        public static async Task<string> GetPaymentSecretAsync(
            this IConfigAdminRepository repository,
            string field,
            IConfiguration configuration,
            CancellationToken cancellationToken = default)
        {
            var providers = GetProviders(configuration);
            var current = await repository.GetConfigAsync(cancellationToken);
            return field switch
            {
                "paypal_apiClientSecret" when providers.Paypal => current?.Paypal?.ApiClientSecret,
                "stripe_secretKey" when providers.Stripe => current?.Stripe?.SecretKey,
                "stripe_webhookSecret" when providers.Stripe => current?.Stripe?.WebhookSecret,
                _ => null
            };
        }

        public static async Task SaveConfigAsync(
            this IConfigAdminRepository repository,
            Config changes,
            IConfiguration configuration,
            CancellationToken cancellationToken = default)
        {
            var providers = GetProviders(configuration);

            // Both stores replace the whole config. Only the edited tab and new secret values are posted.
            var current = await repository.GetConfigAsync(cancellationToken) ?? new Config();
            current.Email = changes.Email ?? current.Email;
            current.MainSite = changes.MainSite ?? current.MainSite;
            if (providers.Paypal && changes.Paypal != null)
            {
                changes.Paypal.ApiClientSecret ??= current.Paypal?.ApiClientSecret;
                current.Paypal = changes.Paypal;
            }
            if (providers.Stripe && changes.Stripe != null)
            {
                changes.Stripe.SecretKey ??= current.Stripe?.SecretKey;
                changes.Stripe.WebhookSecret ??= current.Stripe?.WebhookSecret;
                current.Stripe = changes.Stripe;
            }

            await repository.SetConfigAsync(current, cancellationToken);
        }

        private static (bool Paypal, bool Stripe) GetProviders(IConfiguration configuration)
        {
            var ecommerce = configuration.GetSection("Ecommerce");
            if (!ecommerce.GetValue<bool>("Enabled"))
            {
                return default;
            }

            // Hosts predating Providers only have the PayPal tab.
            var providers = ecommerce.GetSection("Providers").Get<string[]>() ?? ["Paypal"];
            return (providers.Contains("Paypal", StringComparer.OrdinalIgnoreCase),
                providers.Contains("Stripe", StringComparer.OrdinalIgnoreCase));
        }
    }
}
