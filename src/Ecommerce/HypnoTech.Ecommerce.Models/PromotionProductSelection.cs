namespace HypnoTech.Ecommerce.Models
{
    public class PromotionProductSelection
    {
        public bool WholeShop { get; set; }

        public string Category { get; set; }

        public string SubCategory { get; set; }

        public string FormatId { get; set; }

        public string MerchId { get; set; }

        public string OptionId { get; set; }

        public bool Matches(MerchItem item, string optionId)
        {
            if (WholeShop)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(MerchId))
            {
                return item.Id == MerchId && (string.IsNullOrEmpty(OptionId) || optionId == OptionId);
            }

            if (!string.IsNullOrEmpty(FormatId))
            {
                return item.FormatId == FormatId;
            }

            return !string.IsNullOrEmpty(Category) && item.Category == Category &&
                (string.IsNullOrEmpty(SubCategory) || item.SubCategory == SubCategory);
        }
    }
}
