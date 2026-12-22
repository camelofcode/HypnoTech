using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Areas.Settings.Validation
{
    public static class PostageProfileValidator
    {
        public static string Validate(this PostageProfile profile)
        {
            if (string.IsNullOrWhiteSpace(profile.Name))
            {
                return "Postage Profile name is required";
            }

            foreach (var region in new[]
            {
                profile.UnitedKingdom, profile.EuropeanUnion,
                profile.RestOfWorld1, profile.RestOfWorld2, profile.RestOfWorld3
            })
            {
                if (region == null || !ValidPrice(region.Alone) || !ValidPrice(region.WithOthers) ||
                    (region.TrackingSurcharge.HasValue && !ValidPrice(region.TrackingSurcharge.Value)))
                {
                    return "Enter prices greater than £0.00 with up to two decimal places.";
                }
            }

            return string.Empty;
        }

        private static bool ValidPrice(decimal price) => price > 0m && decimal.Round(price, 2) == price;
    }
}
