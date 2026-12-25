using System.Collections.Generic;
using System.Threading.Tasks;
using HypnoTech.Common.Security;
using HypnoTech.Ecommerce.Areas.Settings.Models;
using HypnoTech.Ecommerce.Dal.Repositories;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using Microsoft.AspNetCore.Mvc;
using Vereyon.Web;

namespace HypnoTech.Ecommerce.Areas.Settings.Controllers
{
    [Area("Settings")]
    [RoleAuthorize("promotions")]
    public class PromotionsController : Controller
    {
        private const string InvalidFields = "Check the dates, amounts and quantities.";
        private readonly IPromotionRepository _repository;
        private readonly IMerchRepository _merch;
        private readonly IFlashMessage _flashMessage;

        public PromotionsController(IPromotionRepository repository, IMerchRepository merch, IFlashMessage flashMessage)
        {
            _repository = repository;
            _merch = merch;
            _flashMessage = flashMessage;
        }

        public Task<IActionResult> Index() => ShowPromotionsAsync();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(Promotion promotion)
        {
            var error = ModelState.IsValid
                ? await _repository.SavePromotionAsync(promotion, HttpContext.RequestAborted)
                : InvalidFields;
            if (error != null)
            {
                return await ShowPromotionsAsync(promotion, error);
            }

            _flashMessage.Confirmation($"Promotion '{promotion.Name}' saved.");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Preview(Promotion promotion, List<BasketItemSummary> items)
        {
            var preview = ModelState.IsValid
                ? await _repository.PreviewAsync(_merch, promotion, items, HttpContext.RequestAborted)
                : new PromotionPreview { Error = InvalidFields };
            return PartialView("_PreviewResult", preview);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(string id)
        {
            await _repository.RemovePromotionAsync(id, HttpContext.RequestAborted);
            _flashMessage.Confirmation("Promotion removed.");
            return RedirectToAction(nameof(Index));
        }

        private async Task<IActionResult> ShowPromotionsAsync(Promotion editing = null, string error = null)
        {
            var token = HttpContext.RequestAborted;
            return View("Index", new PromotionsViewModel
            {
                Promotions = await _repository.GetPromotionsAsync(token),
                Choices = PromotionsViewModel.GetChoices(await _merch.GetMerchFlattenedAsync(token)),
                Editing = editing,
                Error = error
            });
        }
    }
}
