using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;

namespace HypnoTech.Ecommerce.Frontend.Services
{
    public sealed class PendingStripeCheckout
    {
        private const string Cookie = "stripe_checkout";
        private sealed record State(string SessionId, string Fingerprint, string[] PromotionIds);

        private readonly HttpContext _context;
        private readonly IDataProtector _protector;
        private readonly IOrderRepository _orders;
        private readonly State _state;
        private Task<Order> _order;

        public PendingStripeCheckout(IHttpContextAccessor accessor, IDataProtectionProvider protection, IOrderRepository orders)
        {
            _context = accessor.HttpContext;
            _orders = orders;
            _protector = protection.CreateProtector("HypnoTech.Ecommerce.StripeCheckout.v1");
            if (_context?.Request.Cookies[Cookie] is string value)
            {
                try
                {
                    _state = JsonSerializer.Deserialize<State>(_protector.Unprotect(value));
                }
                catch (CryptographicException)
                {
                    // Never look up a session using an unverified browser value.
                }
            }
        }

        internal Task<Order> GetOrderAsync(CancellationToken cancellationToken) =>
            _order ??= _state?.Fingerprint == null ? Task.FromResult<Order>(null)
                : _orders.GetOrderAsync(_state.SessionId, cancellationToken);

        internal async Task<string[]> GetReservedPromotionsAsync(CancellationToken cancellationToken)
        {
            if (_state?.PromotionIds.Length > 0 &&
                await GetOrderAsync(cancellationToken) is { Status: "CREATED", PromotionReservationId: not null })
            {
                return _state.PromotionIds;
            }
            return [];
        }

        // Equal totals alone cannot distinguish variants, addresses or promotion allocations.
        internal static string Fingerprint(CheckoutDetails details, PostageAddress address, string code)
        {
            var input = new
            {
                Items = details.Items.OrderBy(i => i.Summary.MerchId).ThenBy(i => i.Summary.OptionId)
                    .ThenBy(i => i.PromotionId).ThenBy(i => i.UnitDiscount),
                Promotions = details.GetLimitedPromotionIds().Order(),
                Code = code?.Trim().ToUpperInvariant(),
                details.Tracked,
                details.Postage,
                details.DeliveryDiscount,
                details.SpecialDeliveryCost,
                address.Name,
                address.Address1,
                address.Address2,
                address.Town,
                address.Region,
                address.CountryCode,
                address.PostalCode
            };
            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));
        }

        internal bool Matches(string fingerprint) => _state?.Fingerprint == fingerprint;

        internal bool IsSession(string sessionId) => _state != null && _state.SessionId == sessionId;

        internal void Remember(string sessionId, string fingerprint, string[] promotionIds)
        {
            var state = new State(sessionId, fingerprint, promotionIds);
            _context?.Response.Cookies.Append(Cookie, _protector.Protect(JsonSerializer.Serialize(state)),
                new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, IsEssential = true });
        }

        // Keep receipt access on refresh without treating a new, identical basket as a retry.
        internal void Confirm(string sessionId)
        {
            if (IsSession(sessionId) && _state.Fingerprint != null)
            {
                Remember(sessionId, null, []);
            }
        }

        internal void Forget(string sessionId)
        {
            if (IsSession(sessionId))
            {
                _context.Response.Cookies.Delete(Cookie);
            }
        }
    }
}
