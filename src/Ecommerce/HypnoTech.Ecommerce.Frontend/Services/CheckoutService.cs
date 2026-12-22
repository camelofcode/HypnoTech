using System;
using System.Linq;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Emails;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Models.Emails;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using System.Threading;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public class CheckoutService : ICheckoutService
    {
        private readonly IMerchRepository _merchRepository;
        private readonly ICountryRepository _countryRepository;
        private readonly IPostageProfileRepository _postageProfileRepository;
        private readonly IPayPalService _payPalService;
        private readonly IOrderRepository _orderRepository;
        private readonly IEmailService _emailService;
        private readonly IDownloadCodeRepository _downloadCodeRepository;
        private readonly IConfigAdminRepository _config;
        private readonly IStripeService _stripeService;
        private readonly CheckoutConfiguration _checkoutConfiguration;
        private readonly IPromotionService _promotions;

        public CheckoutService(IMerchRepository merchRepository, ICountryRepository countryRepository,
            IPostageProfileRepository postageProfileRepository, IPayPalService payPalService,
            IOrderRepository orderRepository, IEmailService emailService,
            IDownloadCodeRepository downloadCodeRepository, IConfigAdminRepository config,
            IStripeService stripeService, CheckoutConfiguration checkoutConfiguration, IPromotionService promotions)
            : this(merchRepository, countryRepository, postageProfileRepository, payPalService,
                orderRepository, emailService, downloadCodeRepository, config, stripeService, checkoutConfiguration)
        {
            _promotions = promotions;
        }

        public CheckoutService(IMerchRepository merchRepository, ICountryRepository countryRepository,
            IPostageProfileRepository postageProfileRepository, IPayPalService payPalService,
            IOrderRepository orderRepository, IEmailService emailService,
            IDownloadCodeRepository downloadCodeRepository, IConfigAdminRepository config,
            IStripeService stripeService, CheckoutConfiguration checkoutConfiguration)
            : this(merchRepository, countryRepository, postageProfileRepository, payPalService,
                orderRepository, emailService, downloadCodeRepository, config)
        {
            _stripeService = stripeService;
            _checkoutConfiguration = checkoutConfiguration;
        }

        public CheckoutService(IMerchRepository merchRepository, ICountryRepository countryRepository, IPostageProfileRepository postageProfileRepository, IPayPalService payPalService, IOrderRepository orderRepository, IEmailService emailService, IDownloadCodeRepository downloadCodeRepository, IConfigAdminRepository config)
        {
            _merchRepository = merchRepository;
            _countryRepository = countryRepository;
            _postageProfileRepository = postageProfileRepository;
            _payPalService = payPalService;
            _orderRepository = orderRepository;
            _emailService = emailService;
            _downloadCodeRepository = downloadCodeRepository;
            _config = config;
        }

        public async Task<CheckoutViewModel> GetCheckoutAsync(CancellationToken cancellationToken = default)
        {
            var config = _checkoutConfiguration == null ? await _config.GetConfigAsync(cancellationToken)
                : await _checkoutConfiguration.GetAsync(cancellationToken);
            return new CheckoutViewModel(await _countryRepository.GetCountriesAsync(cancellationToken))
            {
                PaypalEnabled = CheckoutConfiguration.PaypalEnabled(config?.Paypal),
                StripeEnabled = _stripeService != null && CheckoutConfiguration.StripeEnabled(config?.Stripe)
            };
        }

        public Task<CheckoutDetails> GetCheckoutDetailsAsync(
            CheckoutSummary summary,
            CancellationToken cancellationToken = default) =>
            CalculateAsync(summary, false, cancellationToken);

        private async Task<CheckoutDetails> CalculateAsync(
            CheckoutSummary summary, bool validateBasket, CancellationToken cancellationToken)
        {
            var country = await _countryRepository.GetCountryByCodeAsync(summary.CountryCode, cancellationToken);
            if (country == null)
            {
                return null;
            }
            var region = country.Region;
            if (validateBasket && region is not ("UK" or "EU" or "ROW1" or "ROW2" or "ROW3"))
            {
                return null;
            }
            var merchItems = await _merchRepository.GetMerchFlattenedAsync(cancellationToken);
            var pricing = new BasketPricing(summary, merchItems);
            if (validateBasket && pricing.HasUnavailableItems)
            {
                return null;
            }

            var basket = _promotions == null ? pricing.Calculate() : await _promotions.CalculateAsync(pricing, cancellationToken);
            var details = new CheckoutDetails(summary.SpecialDelivery)
            {
                PromotionCodeMessage = basket.PromotionCodeMessage,
                Items = basket.Items.OrderBy(item => item.DisplayName).ToList()
            };
            foreach (var item in pricing.Merchandise)
            {
                var profile = await _postageProfileRepository.GetProfileAsync(item.PostageProfile, cancellationToken);
                if (profile == null)
                {
                    return null;
                }
                details.AddPostage(item, profile, region);
            }

            return details;
        }

        private async Task<(CheckoutDetails Details, string Error)> PaymentDetailsAsync(
            CheckoutSummary summary, PostageAddress address, CancellationToken cancellationToken)
        {
            const string invalid = "Please check your basket and delivery address.";
            if (address == null || summary?.Items is not { Count: > 0 } ||
                string.IsNullOrWhiteSpace(address.Name) ||
                string.IsNullOrWhiteSpace(address.Address1) || string.IsNullOrWhiteSpace(address.Town) ||
                string.IsNullOrWhiteSpace(address.Region) || string.IsNullOrWhiteSpace(address.CountryCode) ||
                address.CountryCode != summary.CountryCode)
            {
                return (null, invalid);
            }
            var details = await CalculateAsync(summary, true, cancellationToken);
            if (details == null || details.Total <= 0 || details.Tracked != summary.SpecialDelivery)
            {
                return (null, invalid);
            }
            if (summary.ExpectedTotal.HasValue && summary.ExpectedTotal.Value != details.Total)
            {
                return (null, "The total has changed. Please review your updated basket before paying.");
            }
            return (details, null);
        }

        public async Task<PaypalCreateResponse> PayAsync(
            CheckoutSummary summary,
            PostageAddress address,
            CancellationToken cancellationToken = default)
        {
            var (details, error) = await PaymentDetailsAsync(summary, address, cancellationToken);
            if (error != null)
            {
                return PaypalCreateResponse.Invalid(error);
            }
            var payPalResponse = await _payPalService.CreatePaymentAsync(
                details,
                address,
                cancellationToken);

            if (payPalResponse.Status == "SUCCESS")
            {
                await _orderRepository.SaveOrderAsync(payPalResponse.Order, cancellationToken);
            }

            return payPalResponse;
        }

        public async Task<StripeCreateResponse> PayWithStripeAsync(
            CheckoutSummary summary, PostageAddress address, CancellationToken cancellationToken = default)
        {
            var stripe = (await _checkoutConfiguration.GetAsync(cancellationToken)).Stripe;
            if (!CheckoutConfiguration.StripeEnabled(stripe))
            {
                return StripeCreateResponse.Invalid("Stripe checkout is unavailable.");
            }
            var (details, error) = await PaymentDetailsAsync(summary, address, cancellationToken);
            if (error != null)
            {
                return StripeCreateResponse.Invalid(error);
            }
            if (!string.IsNullOrWhiteSpace(stripe.AllowedShippingCountries) &&
                !stripe.AllowedShippingCountries.Split(',', StringSplitOptions.TrimEntries)
                    .Contains(address.CountryCode, StringComparer.OrdinalIgnoreCase))
            {
                return StripeCreateResponse.Invalid("Stripe delivery is unavailable for the selected country.");
            }

            var response = await _stripeService.CreatePaymentAsync(details, address, stripe, cancellationToken);
            if (response.Status == "SUCCESS")
            {
                await _orderRepository.SaveOrderAsync(response.Order, cancellationToken);
            }
            return response;
        }

        public async Task<bool> StripeWebhookAsync(
            string body, string signature, CancellationToken cancellationToken = default)
        {
            var config = await _checkoutConfiguration.GetAsync(cancellationToken);
            var result = await _stripeService.ProcessWebhookAsync(body, signature, config.Stripe, cancellationToken);
            if (result.Completion != null)
            {
                await CompleteOrderAsync(result.Completion, config.Email, cancellationToken);
            }
            return result.Accepted;
        }

        public async Task<string> GetStripeOrderStatusAsync(
            string sessionId, CancellationToken cancellationToken = default)
        {
            if (sessionId?.StartsWith("cs_", StringComparison.Ordinal) != true)
            {
                return null;
            }
            return (await _orderRepository.GetOrderAsync(sessionId, cancellationToken))?.Status;
        }

        public async Task<PaypalExecuteResponse> CompleteAsync(
            string paymentId,
            string payerId,
            CancellationToken cancellationToken = default)
        {
            var emailConfig = (await _config.GetConfigAsync(cancellationToken)).Email;
            var payPalResponse = await _payPalService.ExecutePaymentAsync(
                paymentId,
                payerId,
                cancellationToken);

            if (payPalResponse.Status == "SUCCESS")
            {
                payPalResponse.Order = await CompleteOrderAsync(
                    payPalResponse.ToPaymentCompletion(), emailConfig, cancellationToken);
            }

            return payPalResponse;
        }

        private async Task<Order> CompleteOrderAsync(
            PaymentCompletion completion, EmailConfig emailConfig, CancellationToken cancellationToken)
        {
            var order = await _orderRepository.CompleteOrderAsync(completion, cancellationToken);
            if (order == null)
            {
                return await _orderRepository.GetOrderAsync(completion.PaymentId, cancellationToken);
            }

            if (!string.IsNullOrEmpty(order.EmailAddress))
            {
                var response = await _downloadCodeRepository.AssignDownloadCodesAsync(
                    order,
                    cancellationToken);
                await _emailService.SendEmailAsync(
                    order.EmailAddress,
                    "CustomerOrder",
                    "Order",
                    new CustomerOrderEmailViewModel(
                        order,
                        response.AssignedDownloadCodes),
                    cancellationToken);

                if (response.ExpiredCollections.Any())
                {
                    await _emailService.SendEmailAsync(
                        emailConfig.DefaultRecipient,
                        "DownloadCodesDepleted",
                        "DownloadCodesDepleted",
                        new DownloadCodesDepletedEmailViewModel(response.ExpiredCollections),
                        cancellationToken);
                }
            }

            await _emailService.SendEmailAsync(
                emailConfig.DefaultRecipient,
                "AdminOrder",
                "Order",
                new OrderEmailViewModel(order),
                cancellationToken);
            return order;
        }

        public Task CancelAsync(string paymentId, CancellationToken cancellationToken = default)
        {
            // A PayPal cancellation URL must never cancel an embedded Stripe session.
            return paymentId?.StartsWith("cs_", StringComparison.Ordinal) == true
                ? Task.CompletedTask
                : _orderRepository.CancelOrderAsync(paymentId, cancellationToken);
        }
    }
}
