using System;
using System.Collections.Generic;
using System.Linq;

namespace HypnoTech.Ecommerce.Models.Basket
{
    internal static class PromotionPricing
    {
        // Only keep counts and spend that can affect the price of the remaining units.
        private readonly record struct Use(int Bought, int Rewards, decimal Spend);
        private record Choice(int Index, Promotion Offer, bool Qualifies, bool Reward, bool MixAndMatch);
        private record Allocation(BasketItemDetails Line, Promotion Offer, decimal Saving, Allocation Previous);
        private record Quote(decimal Saving, bool UsesCode, Allocation Last)
        {
            public bool BetterThan(Quote other) => Saving > other.Saving ||
                (Saving == other.Saving && !UsesCode && other.UsesCode);
        }

        private static readonly IEqualityComparer<Use[]> SameUses = EqualityComparer<Use[]>.Create(
            (left, right) => left.AsSpan().SequenceEqual(right),
            uses =>
            {
                var hash = new HashCode();
                foreach (var use in uses)
                {
                    hash.Add(use);
                }
                return hash.ToHashCode();
            });

        public static List<BasketItemDetails> Apply(List<BasketItemDetails> lines, IEnumerable<Promotion> promotions)
        {
            var offers = promotions.Where(p => p.RequiredQuantity > 0 && p.MaximumUsesPerOrder is not <= 0 &&
                (p.Type != PromotionType.BuyXGetY || p.RewardQuantity > 0))
                .OrderBy(p => !string.IsNullOrWhiteSpace(p.Code))
                .ThenBy(p => p.Id, StringComparer.Ordinal).ToArray();
            if (offers.Length == 0 || lines.Count == 0)
            {
                return lines;
            }

            // Work from expensive to cheap so a mix-and-match reward never costs more
            // than its qualifying item. Product and option IDs break equal-price ties.
            var ordered = lines.OrderByDescending(line => line.UnitPrice)
                .ThenBy(line => line.Summary.MerchId, StringComparer.Ordinal)
                .ThenBy(line => line.Summary.OptionId, StringComparer.Ordinal);
            var quotes = new Dictionary<Use[], Quote>(SameUses) { [new Use[offers.Length]] = new Quote(0m, false, null) };

            var choices = MatchOffers(lines, offers);
            foreach (var line in ordered)
            {
                var matches = choices[line];
                for (int unit = 0; unit < line.Quantity && matches.Count > 0; unit++)
                {
                    quotes = PriceUnit(quotes, line, matches);
                }
            }

            var best = new Quote(0m, false, null);
            foreach (var (uses, quote) in quotes)
            {
                if (quote.BetterThan(best) && uses.Zip(offers, Complete).All(ok => ok))
                {
                    best = quote;
                }
            }
            return PriceLines(lines, best.Last);
        }

        internal static HashSet<BasketItemDetails> QualifyingLines(List<BasketItemDetails> lines, Promotion offer) =>
            lines.Where(line => offer.QualifyingProducts.Any(
                selection => selection.Matches(line.Product, line.Summary.OptionId))).ToHashSet();

        internal static HashSet<BasketItemDetails> RewardLines(List<BasketItemDetails> lines, Promotion offer) =>
            lines.Where(line => offer.RewardProducts.Any(
                selection => selection.Matches(line.Product, line.Summary.OptionId))).ToHashSet();

        private static Dictionary<BasketItemDetails, List<Choice>> MatchOffers(
            List<BasketItemDetails> lines, Promotion[] offers)
        {
            var matches = lines.ToDictionary(line => line, _ => new List<Choice>());
            for (int index = 0; index < offers.Length; index++)
            {
                var offer = offers[index];
                var qualifying = QualifyingLines(lines, offer);
                if (qualifying.Sum(line => line.Quantity) < offer.RequiredQuantity ||
                    qualifying.Sum(line => line.RowPrice) < offer.MinimumSpend)
                {
                    continue;
                }

                var rewards = offer.Type == PromotionType.BuyXGetY ? RewardLines(lines, offer) : [];
                if (offer.Type == PromotionType.BuyXGetY && rewards.Sum(line => line.Quantity) < offer.RewardQuantity)
                {
                    continue;
                }

                var mixAndMatch = qualifying.SetEquals(rewards);
                foreach (var line in qualifying.Union(rewards))
                {
                    matches[line].Add(new Choice(index, offer, qualifying.Contains(line), rewards.Contains(line), mixAndMatch));
                }
            }
            return matches;
        }

        private static Dictionary<Use[], Quote> PriceUnit(Dictionary<Use[], Quote> quotes,
            BasketItemDetails line, List<Choice> choices)
        {
            // Keep the full-price option. Every alternative starts from the previous
            // quotes so this physical unit can only participate in one offer.
            var next = new Dictionary<Use[], Quote>(quotes, SameUses);
            foreach (var (uses, quote) in quotes)
            {
                foreach (var choice in choices)
                {
                    var use = uses[choice.Index];
                    foreach (var (updated, saving) in Options(choice, use, line.UnitPrice))
                    {
                        var key = (Use[])uses.Clone();
                        key[choice.Index] = OutstandingUse(choice.Offer, updated);
                        var candidate = new Quote(quote.Saving + saving,
                            quote.UsesCode || !string.IsNullOrWhiteSpace(choice.Offer.Code),
                            new Allocation(line, choice.Offer, saving, quote.Last));
                        if (!next.TryGetValue(key, out var previous) || candidate.BetterThan(previous))
                        {
                            next[key] = candidate;
                        }
                    }
                }
            }
            return next;
        }

        // Once an unlimited pair is complete only the unpaired units affect later choices.
        private static Use OutstandingUse(Promotion offer, Use use)
        {
            if (offer.Type == PromotionType.BuyXGetY && offer.MaximumUsesPerOrder == null &&
                offer.MinimumSpend == 0m && use.Bought >= offer.RequiredQuantity && use.Rewards >= offer.RewardQuantity)
            {
                return new Use(use.Bought - offer.RequiredQuantity, use.Rewards - offer.RewardQuantity, 0m);
            }
            return use;
        }

        private static IEnumerable<(Use Updated, decimal Saving)> Options(Choice choice, Use use, decimal price)
        {
            var offer = choice.Offer;
            var limit = offer.MaximumUsesPerOrder ?? int.MaxValue;
            if (offer.Type == PromotionType.BuyXGetY)
            {
                if (choice.Qualifies && use.Bought / offer.RequiredQuantity < limit)
                {
                    yield return (use with
                    {
                        Bought = use.Bought + 1,
                        Spend = Math.Min(offer.MinimumSpend, use.Spend + price)
                    }, 0m);
                }
                if (choice.Reward && use.Rewards / offer.RewardQuantity < limit &&
                    (!choice.MixAndMatch || use.Rewards / offer.RewardQuantity < use.Bought / offer.RequiredQuantity))
                {
                    yield return (use with { Rewards = use.Rewards + 1 }, Saving(offer, price));
                }
                yield break;
            }

            if (offer.Type == PromotionType.Sale && use.Bought >= limit)
            {
                yield break;
            }

            var fixedAmount = offer.Type == PromotionType.MoneyOff && offer.DiscountType == DiscountType.FixedAmount;
            // An unrestricted sale needs no counter. All competing prices for a unit
            // then share one dictionary entry regardless of the number of sales.
            if (!fixedAmount && offer.RequiredQuantity == 1 && offer.MinimumSpend == 0 && offer.MaximumUsesPerOrder == null)
            {
                yield return (use, Saving(offer, price));
                yield break;
            }

            var spendNeeded = fixedAmount ? Math.Max(offer.MinimumSpend, offer.DiscountAmount) : offer.MinimumSpend;
            var quantityNeeded = offer.Type == PromotionType.Sale && offer.MaximumUsesPerOrder.HasValue
                ? limit : offer.RequiredQuantity;
            var updated = new Use(Math.Min(quantityNeeded, use.Bought + 1), 0, Math.Min(spendNeeded, use.Spend + price));
            var saving = fixedAmount ? Saving(offer, updated.Spend) - Saving(offer, use.Spend) : Saving(offer, price);
            yield return (updated, saving);
        }

        private static bool Complete(Use use, Promotion offer)
        {
            if (use == default)
            {
                return true;
            }
            if (use.Bought < offer.RequiredQuantity || use.Spend < offer.MinimumSpend)
            {
                return false;
            }
            return offer.Type != PromotionType.BuyXGetY ||
                (use.Bought % offer.RequiredQuantity == 0 && use.Rewards % offer.RewardQuantity == 0 &&
                 use.Bought / offer.RequiredQuantity == use.Rewards / offer.RewardQuantity);
        }

        private static decimal Saving(Promotion offer, decimal price)
        {
            var amount = offer.DiscountType == DiscountType.Percentage
                ? price * offer.DiscountAmount / 100m : offer.DiscountAmount;
            return Math.Min(price, decimal.Round(amount, 2, MidpointRounding.AwayFromZero));
        }

        private static List<BasketItemDetails> PriceLines(List<BasketItemDetails> lines, Allocation last)
        {
            if (last == null)
            {
                return lines;
            }

            var allocations = new List<Allocation>();
            for (var item = last; item != null; item = item.Previous)
            {
                allocations.Add(item);
            }

            var byLine = allocations.ToLookup(a => a.Line);
            var result = new List<BasketItemDetails>();
            foreach (var line in lines)
            {
                var used = byLine[line];
                var fullPrice = line.Quantity - used.Count();
                if (fullPrice > 0)
                {
                    result.Add(new BasketItemDetails(line, fullPrice, null, 0m));
                }
                foreach (var group in used.GroupBy(a => (a.Offer, a.Saving)))
                {
                    result.Add(new BasketItemDetails(line, group.Count(), group.Key.Offer, group.Key.Saving));
                }
            }
            return result;
        }
    }
}
