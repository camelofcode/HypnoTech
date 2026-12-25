using System;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Frontend.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;

namespace HypnoTech.Demo.Website.Services;

public sealed class DemoPaymentSafety(IConfigAdminRepository repository, IConfiguration configuration)
    : CheckoutConfiguration(repository, configuration)
{
    // The demo admin can exercise both modes. Its storefront accepts sandbox credentials only.
    public override async Task<Config> GetAsync(CancellationToken cancellationToken = default)
    {
        var config = await base.GetAsync(cancellationToken);
        if (config.Stripe?.IsProduction == true)
        {
            config.Stripe = null;
        }
        if (config.Paypal?.IsProduction == true)
        {
            config.Paypal = null;
        }
        return config;
    }

    public static bool IsRealPaymentPath(PathString path)
    {
        return path.StartsWithSegments("/Checkout/Pay", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWithSegments("/Checkout/Complete", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWithSegments("/Checkout/Cancelled", StringComparison.OrdinalIgnoreCase);
    }
}
