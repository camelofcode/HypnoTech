using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Frontend.Extensions;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.Extensions.Configuration;
using Stripe;
using Stripe.Checkout;
using Order = HypnoTech.Ecommerce.Models.Order;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public class StripeService(IOrderRepository orders, IConfiguration configuration)
        : IStripeService
    {
        protected virtual StripeClient BuildClient(StripeConfig config) => new StripeClient(config.SecretKey);

        public async Task<StripeCreateResponse> CreatePaymentAsync(CheckoutDetails details,
            PostageAddress address, StripeConfig config, CancellationToken cancellationToken = default)
        {
            const string unavailable = "Stripe checkout is unavailable. Please try again later.";
            if (!CheckoutConfiguration.StripeEnabled(config))
            {
                return StripeCreateResponse.Invalid(unavailable);
            }

            var currency = Currency(config);
            // The shared basket, postage and PayPal all quote sterling.
            if (currency != "gbp")
            {
                return StripeCreateResponse.Invalid("The Stripe currency must match the shop currency (GBP).");
            }
            var lines = details.Items.Select(item => Line(item.DisplayName, item.Quantity, item.UnitPrice, currency)).ToList();
            var postage = details.Postage + details.SpecialDeliveryCost;
            if (postage > 0)
            {
                lines.Add(Line(details.Tracked ? "Tracked delivery" : "Standard delivery", 1, postage, currency));
            }

            var options = new SessionCreateOptions
            {
                Mode = "payment",
                UiMode = "embedded_page",
                AdaptivePricing = new SessionAdaptivePricingOptions { Enabled = false },
                ReturnUrl = string.IsNullOrWhiteSpace(config.ReturnUrl)
                    ? configuration["HostURL"]?.TrimEnd('/') + "/Checkout/StripeReturn?session_id={CHECKOUT_SESSION_ID}"
                    : config.ReturnUrl,
                LineItems = lines,
                PaymentIntentData = new SessionPaymentIntentDataOptions
                {
                    Shipping = new ChargeShippingOptions
                    {
                        Name = address.Name,
                        Address = new AddressOptions
                        {
                            Line1 = address.Address1,
                            Line2 = address.Address2,
                            City = address.Town,
                            State = address.Region,
                            Country = address.CountryCode,
                            PostalCode = address.PostalCode
                        }
                    }
                }
            };

            Session session;
            try
            {
                session = await BuildClient(config).V1.Checkout.Sessions.CreateAsync(options,
                    new RequestOptions { IdempotencyKey = Guid.NewGuid().ToString("N") }, cancellationToken);
            }
            catch (Exception ex) when (ex is StripeException or HttpRequestException or Newtonsoft.Json.JsonException ||
                ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return StripeCreateResponse.Invalid(unavailable);
            }

            if (session?.Id?.StartsWith("cs_", StringComparison.Ordinal) != true ||
                string.IsNullOrEmpty(session.ClientSecret) ||
                session.Livemode != config.IsProduction || session.Currency != currency ||
                session.AmountTotal != MinorUnits(details.Total))
            {
                return StripeCreateResponse.Invalid(unavailable);
            }

            return Success(session, config, new Order
            {
                PaymentId = session.Id,
                Status = "CREATED",
                DateTime = session.Created,
                Address = address,
                Tracked = details.Tracked,
                TrackingSurcharge = details.Tracked ? details.TrackingSurcharge : null,
                Postage = postage,
                SubTotal = details.SubTotal,
                Total = details.Total,
                DownloadCodeIds = details.DownloadCodeIds,
                Items = details.ToOrderItems()
            });
        }

        private static bool MatchesOrder(Session session, Order order, StripeConfig config) =>
            session?.Id == order.PaymentId && session.Mode == "payment" &&
            session.Livemode == config.IsProduction && session.Currency == Currency(config) &&
            session.AmountTotal == MinorUnits(order.Total);

        public async Task<bool> CanRetryPaymentAsync(Order order, StripeConfig config,
            CancellationToken cancellationToken = default)
        {
            try
            {
                // Cancelling an external approval can leave the Checkout Session open.
                var session = await BuildClient(config).V1.Checkout.Sessions.GetAsync(order.PaymentId,
                    new SessionGetOptions { Expand = ["payment_intent"] }, cancellationToken: cancellationToken);
                return MatchesOrder(session, order, config) && session.Status == "open" &&
                    session.PaymentStatus == "unpaid" && session.PaymentIntent?.Status == "requires_payment_method";
            }
            catch (Exception ex) when (ex is StripeException or HttpRequestException or Newtonsoft.Json.JsonException ||
                ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return false;
            }
        }

        public async Task<StripeCreateResponse> ResumePaymentAsync(Order order, bool unchanged,
            StripeConfig config, CancellationToken cancellationToken = default)
        {
            const string unavailable = "Unable to check the previous Stripe payment. Please try again later.";
            var sessions = BuildClient(config).V1.Checkout.Sessions;
            try
            {
                var session = await sessions.GetAsync(order.PaymentId, cancellationToken: cancellationToken);
                if (!MatchesOrder(session, order, config))
                {
                    return StripeCreateResponse.Invalid(unavailable);
                }
                if (session.Status == "complete" || session.PaymentStatus != "unpaid")
                {
                    return StripeCreateResponse.Invalid("Your previous Stripe payment may already be processing.");
                }
                if (session.Status == "open")
                {
                    if (unchanged)
                    {
                        return string.IsNullOrEmpty(session.ClientSecret)
                            ? StripeCreateResponse.Invalid(unavailable) : Success(session, config, order);
                    }

                    session = await sessions.ExpireAsync(order.PaymentId, cancellationToken: cancellationToken);
                }
                if (session?.Id != order.PaymentId || session.Status != "expired")
                {
                    return StripeCreateResponse.Invalid(unavailable);
                }
            }
            catch (Exception ex) when (ex is StripeException or HttpRequestException or Newtonsoft.Json.JsonException ||
                ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return StripeCreateResponse.Invalid(unavailable);
            }

            // Use the same idempotent release as the signed expiry webhook, which can arrive first.
            await orders.CancelOrderAsync(order.PaymentId, cancellationToken);
            return new StripeCreateResponse { Status = "EXPIRED" };
        }

        public async Task<StripeWebhookResponse> ProcessWebhookAsync(string body, string signature,
            StripeConfig config, CancellationToken cancellationToken = default)
        {
            if (config?.HasWebhookSecret != true || string.IsNullOrEmpty(signature))
            {
                return new(false);
            }

            Event notification;
            try
            {
                notification = EventUtility.ConstructEvent(body, signature, config.WebhookSecret,
                    throwOnApiVersionMismatch: false);
            }
            catch (Exception ex) when (ex is StripeException or Newtonsoft.Json.JsonException or FormatException)
            {
                return new(false);
            }

            if (notification.Type is not ("checkout.session.completed" or "checkout.session.async_payment_succeeded"
                or "checkout.session.expired" or "checkout.session.async_payment_failed"))
            {
                return new(true);
            }
            if (notification.Data?.Object is not Session session || session.Mode != "payment" ||
                notification.Livemode != config.IsProduction || session.Livemode != config.IsProduction ||
                session.Id?.StartsWith("cs_", StringComparison.Ordinal) != true)
            {
                return new(false);
            }

            var order = await orders.GetOrderAsync(session.Id, cancellationToken);
            if (order?.Status != "CREATED")
            {
                return new(true);
            }
            if (notification.Type is "checkout.session.expired" or "checkout.session.async_payment_failed")
            {
                await orders.CancelOrderAsync(session.Id, cancellationToken);
                return new(true);
            }

            // A completed session can still be waiting for a delayed payment method.
            if (session.PaymentStatus != "paid")
            {
                return new(true);
            }
            if (session.AmountTotal != MinorUnits(order.Total) || session.Currency != Currency(config) ||
                string.IsNullOrEmpty(session.PaymentIntentId))
            {
                return new(false);
            }

            var dashboard = session.Livemode ? "https://dashboard.stripe.com/" : "https://dashboard.stripe.com/test/";
            return new(true, new PaymentCompletion
            {
                PaymentId = session.Id,
                SaleId = session.PaymentIntentId,
                SaleUrl = dashboard + "payments/" + session.PaymentIntentId,
                PayerId = session.CustomerId,
                EmailAddress = session.CustomerDetails?.Email ?? session.CustomerEmail
            });
        }

        private static StripeCreateResponse Success(Session session, StripeConfig config, Order order) =>
            new StripeCreateResponse
            {
                Status = "SUCCESS",
                PublishableKey = config.PublishableKey,
                ClientSecret = session.ClientSecret,
                Order = order
            };

        private static string Currency(StripeConfig config) =>
            string.IsNullOrWhiteSpace(config.Currency) ? "gbp" : config.Currency.ToLowerInvariant();

        private static long MinorUnits(decimal amount) => decimal.ToInt64(amount * 100m);

        private static SessionLineItemOptions Line(string name, int quantity, decimal price, string currency) =>
            new SessionLineItemOptions
            {
                Quantity = quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = currency,
                    UnitAmount = MinorUnits(price),
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = name }
                }
            };
    }
}
