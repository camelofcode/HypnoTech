using System.Collections.Generic;
using System.Linq;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Areas.Settings.Models
{
    public class PromotionsViewModel
    {
        public List<Promotion> Promotions { get; set; }
        public List<PromotionChoice> Choices { get; set; }
        public Promotion Editing { get; set; }
        public string Error { get; set; }

        public static List<PromotionChoice> GetChoices(List<MerchItem> catalogue)
        {
            var choices = new List<PromotionChoice>();
            foreach (var category in catalogue.Where(p => !string.IsNullOrEmpty(p.Category)).GroupBy(p => p.Category))
            {
                choices.Add(new("Categories", category.Key, new() { Category = category.Key }));
                foreach (var sub in category.Select(p => p.SubCategory).Where(s => !string.IsNullOrEmpty(s)).Distinct())
                {
                    choices.Add(new("Categories", $"{category.Key} · {sub}", new() { Category = category.Key, SubCategory = sub }));
                }
            }
            foreach (var format in catalogue.Select(p => p.FormatId).Where(id => !string.IsNullOrEmpty(id)).Distinct())
            {
                choices.Add(new("Formats", format, new() { FormatId = format }));
            }
            foreach (var product in catalogue.OrderBy(p => p.Name))
            {
                choices.Add(new("Products and variants", product.Name, new() { MerchId = product.Id })
                { IsBasketItem = product.Options is not { Count: > 0 } });
                foreach (var option in product.Options ?? [])
                {
                    choices.Add(new("Products and variants", $"{product.Name} · {option.Name}",
                        new() { MerchId = product.Id, OptionId = option.Id })
                    { IsBasketItem = true });
                }
            }
            return choices;
        }
    }

    public record PromotionChoice(string Group, string Label, PromotionProductSelection Selection)
    {
        public bool IsBasketItem { get; init; }

        public bool IsSelected(List<PromotionProductSelection> selections) =>
            selections.Any(item => item.Category == Selection.Category && item.SubCategory == Selection.SubCategory &&
                item.FormatId == Selection.FormatId && item.MerchId == Selection.MerchId && item.OptionId == Selection.OptionId);
    }

    public record PromotionFormViewModel(Promotion Promotion, List<PromotionChoice> Choices, string Error);

    public record PromotionProductsViewModel(string Title, string Name, string Prefix,
        List<PromotionProductSelection> Selections, List<PromotionChoice> Choices);
}
