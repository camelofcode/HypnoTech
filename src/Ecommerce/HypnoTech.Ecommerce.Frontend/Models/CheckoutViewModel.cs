using System.Collections.Generic;
using System.Linq;
using HypnoTech.Common.Models.Settings;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend.Models
{
    public class CheckoutViewModel
    {
        public bool PaypalEnabled { get; init; }

        public bool StripeEnabled { get; init; }

        public PostageAddress RetryAddress { get; init; }

        public bool RetryTracked { get; init; }

        public List<Country> Countries { get; }

        public CheckoutViewModel(List<Country> countries)
        {
            Countries = new List<Country>
            {
                new Country
                {
                    DisplayText = "Please select your country"
                }
            };
            Countries = Countries.Concat(countries).ToList();
        }
    }
}
