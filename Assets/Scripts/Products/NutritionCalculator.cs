using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace FoodFood.Products
{
    public static class NutritionCalculator
    {
        private const decimal KilojoulesPerKcal = 4.184m;
        private static readonly NutrientValues Zero = new(0, 0, 0, 0, 0);

        internal static NormalizedNutrition Normalize(
            RawNutritionData raw, JObject nutriments, ProductQuantities quantities)
        {
            string declaredBasis = raw.DeclaredBasis?.Replace(" ", "").ToLowerInvariant();
            QuantityUnit? basis = ResolvePer100Unit(declaredBasis, quantities);
            if (raw.DeclaredUnavailable)
                return new NormalizedNutrition(basis, default, default);

            NutrientValues per100 = ReadStandardValues(nutriments, "_100g");
            // OFF may omit serving values entirely, or emit placeholders without a usable serving.
            NutrientValues perServing = quantities.Serving.HasValue || declaredBasis == "serving" ||
                !string.IsNullOrEmpty(quantities.ServingLabel)
                ? ReadStandardValues(nutriments, "_serving")
                : default;

            if (quantities.Serving is ProductAmount serving && serving.Unit == basis)
            {
                // The source's own value wins when present. Use the other basis to fill missing fields.
                perServing = FillMissing(perServing, Scale(per100, serving.Value / 100m));
                per100 = FillMissing(per100, Scale(perServing, 100m / serving.Value));
            }

            return new NormalizedNutrition(basis, per100, perServing);
        }

        private static QuantityUnit? ResolvePer100Unit(string declaredBasis, ProductQuantities quantities)
        {
            if (declaredBasis == "100ml")
                return QuantityUnit.Milliliter;

            // Legacy "_100g" keys are also used for liquids. Resolve from known units and
            // leave conflicting or absent units unresolved, since density is unavailable.
            QuantityUnit? packageUnit = quantities.Package?.Unit;
            QuantityUnit? servingUnit = quantities.Serving?.Unit;
            if (packageUnit.HasValue && servingUnit.HasValue && packageUnit != servingUnit)
                return null;
            return packageUnit ?? servingUnit;
        }

        private static NutrientValues ReadStandardValues(JObject data, string suffix)
        {
            decimal? kcal = ReadNonNegative(data["energy-kcal" + suffix]);
            decimal? kj = ReadNonNegative(data["energy-kj" + suffix]) ?? ReadNonNegative(data["energy" + suffix]);
            // Standard suffixed nutrient fields are already in grams, regardless of the label's _unit.
            return new NutrientValues(kcal ?? kj / KilojoulesPerKcal,
                ReadNonNegative(data["proteins" + suffix]), ReadNonNegative(data["sugars" + suffix]),
                ReadNonNegative(data["fat" + suffix]), ReadNonNegative(data["salt" + suffix]) ?? ReadNonNegative(data["sodium" + suffix]) * 2.5m,
                ReadNonNegative(data["sodium" + suffix]) * 1000m);
        }

        private static decimal? ReadNonNegative(JToken token)
        {
            // Generous upper bound rejects malformed data and prevents overflow during normalization.
            decimal? number = OpenFoodFactsJson.ReadDecimal(token);
            return number is >= 0 and <= 1_000_000 ? number : null;
        }

        public static NutrientValues Calculate(ProductData product, ProductAmount amount)
        {
            if (product == null)
                throw new ArgumentNullException(nameof(product));
            if (amount.Value == 0)
                return Zero;

            NormalizedNutrition nutrition = product.Nutrition;
            return amount.Unit switch
            {
                QuantityUnit.Serving => Scale(nutrition.PerServing, amount.Value),
                QuantityUnit.Package when product.Quantities.Package is ProductAmount package &&
                    package.Unit == nutrition.Per100Unit => Scale(nutrition.Per100, package.Value / 100m * amount.Value),
                QuantityUnit.Gram or QuantityUnit.Milliliter when amount.Unit == nutrition.Per100Unit =>
                    Scale(nutrition.Per100, amount.Value / 100m),
                _ => default
            };
        }

        /// <summary>Returns null for each total affected by an unknown or incompatible contribution.</summary>
        public static NutrientValues TotalBasket(IEnumerable<BasketItem> basket)
        {
            if (basket == null)
                throw new ArgumentNullException(nameof(basket));

            NutrientValues total = Zero;
            foreach (BasketItem item in basket)
            {
                NutrientValues values = Calculate(item.Product, item.Amount);
                total = new NutrientValues(total.CaloriesKcal + values.CaloriesKcal,
                    total.ProteinGrams + values.ProteinGrams, total.SugarGrams + values.SugarGrams,
                    total.FatGrams + values.FatGrams, total.SaltGrams + values.SaltGrams,
                    total.SodiumMilligrams + values.SodiumMilligrams);
            }
            return total;
        }

        private static NutrientValues FillMissing(NutrientValues values, NutrientValues fallback)
        {
            return new NutrientValues(values.CaloriesKcal ?? fallback.CaloriesKcal,
                values.ProteinGrams ?? fallback.ProteinGrams, values.SugarGrams ?? fallback.SugarGrams,
                values.FatGrams ?? fallback.FatGrams, values.SaltGrams ?? fallback.SaltGrams,
                values.SodiumMilligrams ?? fallback.SodiumMilligrams);
        }

        private static NutrientValues Scale(NutrientValues values, decimal factor)
        {
            return new NutrientValues(values.CaloriesKcal * factor, values.ProteinGrams * factor,
                values.SugarGrams * factor, values.FatGrams * factor, values.SaltGrams * factor,
                values.SodiumMilligrams * factor);
        }
    }
}
