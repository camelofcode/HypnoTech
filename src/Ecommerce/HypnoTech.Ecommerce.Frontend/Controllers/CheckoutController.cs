using System;
using System.IO;
using HypnoTech.Ecommerce.Frontend.Services.Interfaces;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace HypnoTech.Ecommerce.Frontend.Controllers
{
    // Checkout is an intentional full-document boundary and must not inherit SpaController.
    public class CheckoutController : Controller
    {
        private readonly ICheckoutService _checkoutService;

        public CheckoutController(ICheckoutService checkoutService)
        {
            _checkoutService = checkoutService;
        }

        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Index()
        {
            return View(await _checkoutService.GetCheckoutAsync(TempData["StripeRetry"] as string, HttpContext.RequestAborted));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetDetails(CheckoutSummary summary)
        {
            return Ok(await _checkoutService.GetCheckoutDetailsAsync(
                summary,
                HttpContext.RequestAborted));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Pay(CheckoutSummary summary, PostageAddress address)
        {
            var response = await _checkoutService.PayAsync(
                summary,
                address,
                HttpContext.RequestAborted);
            if (response.Status == "SUCCESS")
            {
                TempData["PaymentId"] = response.Order.PaymentId;
            }

            return Ok(response);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [SkipStatusCodePages]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> PayWithStripe(CheckoutSummary summary, PostageAddress address)
        {
            return Ok(await _checkoutService.PayWithStripeAsync(summary, address, HttpContext.RequestAborted));
        }

        [HttpPost]
        [SkipStatusCodePages]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> StripeWebhook()
        {
            using var reader = new StreamReader(Request.Body);
            var body = await reader.ReadToEndAsync(HttpContext.RequestAborted);
            return await _checkoutService.StripeWebhookAsync(
                body, Request.Headers["Stripe-Signature"], HttpContext.RequestAborted)
                ? Ok() : BadRequest();
        }

        [HttpGet]
        [SkipStatusCodePages]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> StripeReturn([FromQuery(Name = "session_id")] string sessionId)
        {
            var result = await _checkoutService.GetStripeReturnAsync(sessionId, HttpContext.RequestAborted);
            if (result.Status == "RETRY")
            {
                TempData["StripeRetry"] = sessionId;
                return RedirectToAction(nameof(Index));
            }
            // Existing host views use the status string as their model.
            ViewData[nameof(Order)] = result.Order;
            return result.Status == null ? NotFound() : View(model: result.Status);
        }

        public async Task<IActionResult> Complete(string payerId, string paymentId)
        {
            paymentId = GetPaymentId(paymentId);

            if (string.IsNullOrEmpty(paymentId))
            {
                throw new Exception("Payment could not be completed as Payment Id could not be found from any source - tried query string, cookie and tempdata to no avail.");
            }

            var result = await _checkoutService.CompleteAsync(
                paymentId,
                payerId,
                HttpContext.RequestAborted);

            return View(result);
        }

        public async Task<IActionResult> Cancelled(string paymentId)
        {
            paymentId = GetPaymentId(paymentId);

            if (!string.IsNullOrEmpty(paymentId))
            {
                await _checkoutService.CancelAsync(paymentId, HttpContext.RequestAborted);
            }

            return View();
        }

        private string GetPaymentId(string paymentId)
        {
            if (!string.IsNullOrEmpty(paymentId))
            {
                return paymentId;
            }

            paymentId = HttpContext.Request.Cookies["paypal_payment_id"];

            if (!string.IsNullOrEmpty(paymentId))
            {
                HttpContext.Response.Cookies.Delete("paypal_payment_id");
                return paymentId;
            }

            if (TempData.ContainsKey("PaymentId"))
            {
                paymentId = TempData["PaymentId"].ToString();
                if (!string.IsNullOrEmpty(paymentId))
                {
                    return paymentId;
                }
            }

            return null;
        }
    }
}
