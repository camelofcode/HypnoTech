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
        private readonly PendingStripeCheckout _pending;

        public CheckoutService(IMerchRepository merchRepository, ICountryRepository countryRepository,
            IPostageProfileRepository postageProfileRepository, IPayPalService payPalService,
            IOrderRepository orderRepository, IEmailService emailService,
            IDownloadCodeRepository downloadCodeRepository, IConfigAdminRepository config,
            IStripeService stripeService, CheckoutConfiguration checkoutConfiguration, IPromotionService promotions,
            PendingStripeCheckout pending)
            : this(merchRepository, countryRepository, postageProfileRepository, payPalService,
                orderRepository, emailService, downloadCodeRepository, config, stripeService, checkoutConfiguration, promotions)
        {
            _pending = pending;
        }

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

        public Task<CheckoutViewModel> GetCheckoutAsync(CancellationToken cancellationToken = default) =>
            GetCheckoutAsync(null, cancellationToken);

        public async Task<CheckoutViewModel> GetCheckoutAsync(string retrySessionId,
            CancellationToken cancellationToken = default)
        {
            var config = _checkoutConfiguration == null ? await _config.GetConfigAsync(cancellationToken)
                : await _checkoutConfiguration.GetAsync(cancellationToken);
            var stripeEnabled = _stripeService != null && CheckoutConfiguration.StripeEnabled(config?.Stripe);
            var retry = stripeEnabled && _pending?.IsSession(retrySessionId) == true
                ? await _pending.GetOrderAsync(cancellationToken) : null;
            return new CheckoutViewModel(await _countryRepository.GetCountriesAsync(cancellationToken))
            {
                PaypalEnabled = CheckoutConfiguration.PaypalEnabled(config?.Paypal),
                StripeEnabled = stripeEnabled,
                RetryAddress = retry?.Status == "CREATED" ? retry.Address : null,
                RetryTracked = retry?.Tracked == true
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

            var details = new CheckoutDetails(summary.SpecialDelivery);
            foreach (var item in pricing.Merchandise)
            {
                var profile = await _postageProfileRepository.GetProfileAsync(item.PostageProfile, cancellationToken);
                if (profile == null)
                {
                    return null;
                }
                details.AddPostage(item, profile, region);
            }

            pricing.Delivery = (region, details.Postage);
            var basket = _promotions == null ? pricing.Calculate() : await _promotions.CalculateAsync(pricing, cancellationToken);
            details.Items = basket.Items.OrderBy(item => item.DisplayName).ToList();
            details.PromotionCodeMessage = basket.PromotionCodeMessage;
            details.DeliveryMessage = basket.DeliveryMessage;
            details.DeliveryDiscount = basket.DeliveryDiscount;
            details.Postage -= basket.DeliveryDiscount?.Amount ?? 0m;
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
            return await StartPaymentAsync(details,
                () => _payPalService.CreatePaymentAsync(details, address, cancellationToken),
                response => response.Status == "SUCCESS" ? response.Order : null,
                PaypalCreateResponse.Invalid, cancellationToken);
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

            var fingerprint = PendingStripeCheckout.Fingerprint(details, address, summary.PromotionCode);
            var previous = _pending == null ? null : await _pending.GetOrderAsync(cancellationToken);
            if (previous?.Status is "COMPLETE" or "SHIPPED" && _pending.Matches(fingerprint))
            {
                _pending.Forget(previous.PaymentId);
                return StripeCreateResponse.Invalid("This order has already been paid for. Please check your confirmation email.");
            }
            if (previous?.Status == "CREATED")
            {
                var resumed = await _stripeService.ResumePaymentAsync(previous, _pending.Matches(fingerprint),
                    stripe, cancellationToken);
                if (resumed.Status != "EXPIRED")
                {
                    return resumed;
                }
            }

            var payment = await StartPaymentAsync(details,
                () => _stripeService.CreatePaymentAsync(details, address, stripe, cancellationToken),
                response => response.Status == "SUCCESS" ? response.Order : null,
                StripeCreateResponse.Invalid, cancellationToken);
            if (payment.Status == "SUCCESS" && payment.Order != null)
            {
                _pending?.Remember(payment.Order.PaymentId, fingerprint, details.GetLimitedPromotionIds());
            }
            else if (previous != null)
            {
                _pending.Forget(previous.PaymentId);
            }
            return payment;
        }

        private async Task<T> StartPaymentAsync<T>(CheckoutDetails details, Func<Task<T>> create,
            Func<T, Order> createdOrder, Func<string, T> invalid, CancellationToken cancellationToken)
        {
            var ids = details.GetLimitedPromotionIds();
            var repository = _orderRepository as IPromotionOrderRepository;
            string reservationId = null;
            if (ids.Length > 0)
            {
                reservationId = Guid.NewGuid().ToString("N");
                if (repository == null || !await repository.TryReservePromotionsAsync(reservationId, ids, cancellationToken))
                {
                    return invalid("A promotion is no longer available. Please review your updated basket before paying.");
                }
            }

            try
            {
                var response = await create();
                var order = createdOrder(response);
                if (order != null)
                {
                    order.PromotionReservationId = reservationId;
                    order.DeliveryDiscount = details.DeliveryDiscount;
                    await _orderRepository.SaveOrderAsync(order, cancellationToken);
                    reservationId = null; // The pending order now owns the reservation.
                }
                return response;
            }
            finally
            {
                if (reservationId != null)
                {
                    // No payment link or client secret was returned to the buyer.
                    await repository.ReleasePromotionsAsync(reservationId, CancellationToken.None);
                }
            }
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
            string sessionId, CancellationToken cancellationToken = default) =>
            (await GetStripeReturnAsync(sessionId, cancellationToken)).Status;

        public async Task<StripeReturnResponse> GetStripeReturnAsync(
            string sessionId, CancellationToken cancellationToken = default)
        {
            if (sessionId?.StartsWith("cs_", StringComparison.Ordinal) != true)
            {
                return new(null);
            }
            var order = await _orderRepository.GetOrderAsync(sessionId, cancellationToken);
            if (_pending?.IsSession(sessionId) != true)
            {
                return new(order?.Status);
            }
            if (order?.Status is "COMPLETE" or "SHIPPED")
            {
                _pending.Confirm(sessionId);
                return new(order.Status, order);
            }
            if (order?.Status == "CREATED")
            {
                var stripe = (await _checkoutConfiguration.GetAsync(cancellationToken)).Stripe;
                if (CheckoutConfiguration.StripeEnabled(stripe) &&
                    await _stripeService.CanRetryPaymentAsync(order, stripe, cancellationToken))
                {
                    return new("RETRY");
                }
            }
            else
            {
                _pending.Forget(sessionId);
            }
            return new(order?.Status);
        }

        public async Task<PaypalExecuteResponse> CompleteAsync(
            string paymentId,
            string payerId,
            CancellationToken cancellationToken = default)
        {
            var emailConfig = (await _config.GetConfigAsync(cancellationToken)).Email;
            // A cancelled PayPal approval must not be executed after its use has been released.
            // Claim it before calling PayPal so cancellation cannot race execution.
            if (_orderRepository is IPromotionOrderRepository orders &&
                (await orders.GetOrderAsync(paymentId, cancellationToken))?.PromotionReservationId != null &&
                (paymentId.StartsWith("cs_", StringComparison.Ordinal) ||
                    !await orders.TryBeginPayPalExecutionAsync(paymentId, cancellationToken)))
            {
                return new PaypalExecuteResponse { Status = "INVALID" };
            }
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
