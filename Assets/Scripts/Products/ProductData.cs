using System;

namespace FoodFood.Products
{
    public enum QuantityUnit { Gram, Milliliter, Serving, Package }

    public readonly struct ProductAmount
    {
        public decimal Value { get; }
        public QuantityUnit Unit { get; }

        public ProductAmount(decimal value, QuantityUnit unit)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (!Enum.IsDefined(typeof(QuantityUnit), unit))
                throw new ArgumentOutOfRangeException(nameof(unit));

            Value = value;
            Unit = unit;
        }
    }

    public sealed class ProductIdentity
    {
        public string Barcode { get; }
        public string Name { get; }
        public string Brand { get; }
        public string ImageUrl { get; internal set; }

        internal ProductIdentity(string barcode, string name, string brand)
        {
            Barcode = barcode;
            Name = name;
            Brand = brand;
        }
    }

    public sealed class ProductQuantities
    {
        public string ServingLabel { get; }
        public ProductAmount? Serving { get; }
        public string PackageLabel { get; }
        public ProductAmount? Package { get; }

        internal ProductQuantities(
            string servingLabel, ProductAmount? serving, string packageLabel, ProductAmount? package)
        {
            ServingLabel = servingLabel;
            Serving = serving;
            PackageLabel = packageLabel;
            Package = package;
        }
    }

    /// <summary>The source values and units as returned by Open Food Facts, before local normalization.</summary>
    public sealed class RawNutritionData
    {
        public string DeclaredBasis { get; }
        public bool DeclaredUnavailable { get; }
        public string NutrimentsJson { get; }

        internal RawNutritionData(string declaredBasis, bool declaredUnavailable, string nutrimentsJson)
        {
            DeclaredBasis = declaredBasis;
            DeclaredUnavailable = declaredUnavailable;
            NutrimentsJson = nutrimentsJson;
        }
    }

    public readonly struct NutrientValues
    {
        public decimal? CaloriesKcal { get; }
        public decimal? ProteinGrams { get; }
        public decimal? SugarGrams { get; }
        public decimal? FatGrams { get; }
        public decimal? SaltGrams { get; }
        public decimal? SodiumMilligrams { get; }

        public bool HasAny => CaloriesKcal.HasValue || ProteinGrams.HasValue || SugarGrams.HasValue ||
            FatGrams.HasValue || SaltGrams.HasValue;
        public bool IsComplete => CaloriesKcal.HasValue && ProteinGrams.HasValue && SugarGrams.HasValue &&
            FatGrams.HasValue && SaltGrams.HasValue;

        public NutrientValues(decimal? caloriesKcal, decimal? proteinGrams, decimal? sugarGrams,
            decimal? fatGrams, decimal? saltGrams, decimal? sodiumMilligrams = null)
        {
            CaloriesKcal = caloriesKcal;
            ProteinGrams = proteinGrams;
            SugarGrams = sugarGrams;
            FatGrams = fatGrams;
            SaltGrams = saltGrams;
            SodiumMilligrams = sodiumMilligrams ?? saltGrams * 400m;
        }
    }

    public readonly struct NormalizedNutrition
    {
        public QuantityUnit? Per100Unit { get; }
        public NutrientValues Per100 { get; }
        public NutrientValues PerServing { get; }

        internal NormalizedNutrition(QuantityUnit? per100Unit, NutrientValues per100, NutrientValues perServing)
        {
            Per100Unit = per100Unit;
            Per100 = per100;
            PerServing = perServing;
        }
    }

    public enum NutritionValidation { Missing, Partial, Complete }

    public sealed class ProductSource
    {
        public string Name => "Open Food Facts";
        public string ProductUrl { get; }
        public DateTimeOffset RetrievedAtUtc { get; }

        internal ProductSource(string barcode, DateTimeOffset retrievedAtUtc)
        {
            ProductUrl = $"https://world.openfoodfacts.org/product/{barcode}";
            RetrievedAtUtc = retrievedAtUtc;
        }
    }

    public sealed class ProductData
    {
        public ProductIdentity Identity { get; }
        public ProductQuantities Quantities { get; }
        public RawNutritionData RawNutrition { get; }
        public NormalizedNutrition Nutrition { get; }
        public ProductSource Source { get; }

        // Complete means all five nutrients are usable on at least one basis.
        public NutritionValidation Validation =>
            Nutrition.PerServing.IsComplete || (Nutrition.Per100Unit.HasValue && Nutrition.Per100.IsComplete)
                ? NutritionValidation.Complete
                : Nutrition.Per100.HasAny || Nutrition.PerServing.HasAny
                    ? NutritionValidation.Partial : NutritionValidation.Missing;

        internal ProductData(ProductIdentity identity, ProductQuantities quantities, RawNutritionData rawNutrition,
            NormalizedNutrition nutrition, ProductSource source)
        {
            Identity = identity;
            Quantities = quantities;
            RawNutrition = rawNutrition;
            Nutrition = nutrition;
            Source = source;
        }
    }

    public sealed class GameProduct
    {
        public ProductData Product { get; }
        public decimal SimulatedPriceBaht { get; }

        internal GameProduct(ProductData product, decimal simulatedPriceBaht)
        {
            Product = product;
            SimulatedPriceBaht = simulatedPriceBaht;
        }
    }

    public readonly struct BasketItem
    {
        public ProductData Product { get; }
        public ProductAmount Amount { get; }

        public BasketItem(ProductData product, ProductAmount amount)
        {
            Product = product ?? throw new ArgumentNullException(nameof(product));
            Amount = amount;
        }
    }
}
