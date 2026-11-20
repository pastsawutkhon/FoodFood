using System;
using System.IO;
using FoodFood.Products;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class ProductDataTests
{
    private const string Barcode = "5449000000996";
    private static readonly DateTimeOffset FetchedAt = new(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);

    [TestCase("5449000000996", true)]
    [TestCase(" 737628064502 ", true)]
    [TestCase("5449000000995", false)]
    [TestCase("0000000000000", false)]
    [TestCase("abc", false)]
    public void ValidatesGTIN(string input, bool expected)
    {
        Assert.That(ProductBarcode.IsValid(input), Is.EqualTo(expected));
    }

    [Test]
    public void DistinguishesZeroMissingAndEstimatedValues()
    {
        var raw = ProductJson(new JObject { ["fat_100g"] = 0, ["salt_100g"] = "-1" });
        raw["nutriments_estimated"] = new JObject { ["sugars_100g"] = 0 };
        ProductData product = OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt);

        Assert.That(product.Nutrition.Per100.FatGrams, Is.EqualTo(0m));
        Assert.That(product.Nutrition.Per100.SaltGrams, Is.Null);
        Assert.That(product.Nutrition.Per100.SugarGrams, Is.Null);
        Assert.That(product.Validation, Is.EqualTo(NutritionValidation.Partial));

        raw["no_nutrition_data"] = "on";
        Assert.That(OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt).Validation,
            Is.EqualTo(NutritionValidation.Missing));
    }

    [Test]
    public void NormalizesVolumeAndEnergyWithIndependentPackageAndServingAmounts()
    {
        var raw = ProductJson(new JObject
        {
            ["energy-kj_100g"] = 418.4m, ["sugars_100g"] = 2.25m, ["salt_100g"] = 0.02m,
            ["fat_100g"] = 0, ["proteins_100g"] = 0, ["salt_unit"] = "mg",
            ["sugars_serving"] = "3.4"
        });
        raw["product_quantity"] = "0.5";
        raw["product_quantity_unit"] = "L";
        raw["serving_quantity"] = 150;
        raw["serving_quantity_unit"] = "ml";

        ProductData product = OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt);
        Assert.That(product.Quantities.Package.Value.Value, Is.EqualTo(500m));
        Assert.That(product.Nutrition.Per100Unit, Is.EqualTo(QuantityUnit.Milliliter));
        Assert.That(product.Nutrition.PerServing.CaloriesKcal, Is.EqualTo(150m));
        Assert.That(product.Nutrition.PerServing.SugarGrams, Is.EqualTo(3.4m));
        Assert.That(product.Nutrition.PerServing.SaltGrams, Is.EqualTo(0.03m));
        Assert.That(NutritionCalculator.Calculate(product, new ProductAmount(2, QuantityUnit.Package)).CaloriesKcal,
            Is.EqualTo(1000m));
        Assert.That(NutritionCalculator.Calculate(product, new ProductAmount(80, QuantityUnit.Gram)).HasAny, Is.False);
    }

    [Test]
    public void BasketPropagatesUnknownFieldsAndCombinesCompatibleAmounts()
    {
        ProductData drink = OpenFoodFactsJson.ReadProduct(ProductJson(new JObject
        {
            ["energy-kcal_100g"] = 43, ["sugars_100g"] = 10
        }), Barcode, FetchedAt);
        var solidJson = ProductJson(new JObject { ["energy-kcal_100g"] = 200, ["fat_100g"] = 5 });
        solidJson["product_quantity_unit"] = "g";
        ProductData solid = OpenFoodFactsJson.ReadProduct(solidJson, Barcode, FetchedAt);

        NutrientValues total = NutritionCalculator.TotalBasket(new[]
        {
            new BasketItem(drink, new ProductAmount(250, QuantityUnit.Milliliter)),
            new BasketItem(solid, new ProductAmount(25, QuantityUnit.Gram))
        });

        Assert.That(total.CaloriesKcal, Is.EqualTo(157.5m));
        Assert.That(total.SugarGrams, Is.Null);
        Assert.That(total.FatGrams, Is.Null);
        Assert.That(NutritionCalculator.TotalBasket(Array.Empty<BasketItem>()).CaloriesKcal, Is.EqualTo(0m));
    }

    [Test]
    public void DoesNotUsePackageAsServingOrConvertConflictingUnits()
    {
        var raw = ProductJson(new JObject { ["sugars_100g"] = 8, ["sugars_serving"] = 0 });
        ProductData noServing = OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt);
        Assert.That(noServing.Nutrition.PerServing.SugarGrams, Is.Null);

        raw["serving_quantity"] = 25;
        raw["serving_quantity_unit"] = "g";
        ((JObject)raw["nutriments"]).Remove("sugars_serving");
        ProductData conflicting = OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt);

        Assert.That(conflicting.Nutrition.Per100Unit, Is.Null);
        Assert.That(conflicting.Nutrition.PerServing.SugarGrams, Is.Null);
        Assert.That(NutritionCalculator.Calculate(conflicting, new ProductAmount(1, QuantityUnit.Package)).HasAny, Is.False);
    }

    [Test]
    public void UsesUnambiguousLabelsAndScalesFromDeclaredServing()
    {
        var raw = ProductJson(new JObject { ["sugars_serving"] = 8 });
        raw["nutrition_data_per"] = "serving";
        raw.Remove("product_quantity");
        raw.Remove("product_quantity_unit");
        raw["quantity"] = "2 x 160 ml";
        raw["serving_size"] = "1,6 dl";

        ProductData product = OpenFoodFactsJson.ReadProduct(raw, Barcode, FetchedAt);
        Assert.That(product.Quantities.Serving.Value.Value, Is.EqualTo(160m));
        Assert.That(product.Quantities.Package, Is.Null);
        Assert.That(product.Nutrition.Per100.SugarGrams, Is.EqualTo(5m));
        Assert.That(NutritionCalculator.Calculate(product, new ProductAmount(80, QuantityUnit.Milliliter)).SugarGrams,
            Is.EqualTo(4m));
        Assert.That(NutritionCalculator.Calculate(product, new ProductAmount(1, QuantityUnit.Package)).SugarGrams, Is.Null);
    }

    [Test]
    public void PrefersReportedSodiumAndConvertsSaltWhenNeeded()
    {
        var product = ProductJson(new JObject { ["sodium_100g"] = 0.0063m, ["salt_100g"] = 0.00275m });
        Assert.AreEqual(6.3m, OpenFoodFactsJson.ReadProduct(product, Barcode, FetchedAt).Nutrition.Per100.SodiumMilligrams);
        ((JObject)product["nutriments"]).Remove("sodium_100g");
        Assert.AreEqual(1.1m, OpenFoodFactsJson.ReadProduct(product, Barcode, FetchedAt).Nutrition.Per100.SodiumMilligrams);
    }

    [Test]
    public void ReadsV3EnvelopeAndRejectsWrongBarcode()
    {
        string found = Envelope(ProductJson(new JObject()));
        Assert.That(OpenFoodFactsService.ReadResponse(found, Barcode, FetchedAt).Status, Is.EqualTo(ProductLookupStatus.Success));
        Assert.That(OpenFoodFactsService.ReadResponse(found, "3017620422003", FetchedAt).Status,
            Is.EqualTo(ProductLookupStatus.InvalidResponse));
        Assert.That(OpenFoodFactsService.ReadResponse("{", Barcode, FetchedAt).Status,
            Is.EqualTo(ProductLookupStatus.InvalidResponse));
        Assert.That(OpenFoodFactsService.ReadResponse("{\"result\":{\"id\":\"product_not_found\"}}", Barcode, FetchedAt).Status,
            Is.EqualTo(ProductLookupStatus.NotFound));
    }

    [Test]
    public void DiskCacheRevalidatesAndRetainsTheOriginalTimestamp()
    {
        string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
        var cache = new ProductCache(path);
        var product = ProductJson(new JObject { ["salt_100g"] = 0.025m });
        var response = OpenFoodFactsService.ReadResponse(Envelope(product), Barcode, FetchedAt);

        try
        {
            cache.Write(Barcode, response);
            cache.Write(Barcode, response); // Replacing an existing cache entry also preserves its contents.
            var hit = new ProductCache(path).Read(Barcode);
            Assert.That(hit.Access, Is.EqualTo(ProductAccess.DiskCache));
            Assert.That(hit.Product.Source.RetrievedAtUtc, Is.EqualTo(FetchedAt));
            Assert.That(hit.Product.Nutrition.Per100.SaltGrams, Is.EqualTo(0.025m));
            Assert.That(hit.Product.Nutrition.Per100.SugarGrams, Is.Null);
        }
        finally
        {
            cache.Remove(Barcode);
            if (Directory.Exists(path))
                Directory.Delete(path);
        }
    }

    [Test]
    public void CuratedPoolHasSixPricedProductsWithCompletePackageNutrition()
    {
        var pool = ProductRepository.Shared.GetCuratedPool();
        Assert.That(pool, Has.Count.EqualTo(6));
        foreach (GameProduct item in pool)
        {
            Assert.That(item.SimulatedPriceBaht, Is.Positive);
            Assert.That(NutritionCalculator.Calculate(item.Product, new ProductAmount(1, QuantityUnit.Package)).IsComplete, Is.True);
        }
    }

    private static JObject ProductJson(JObject nutriments) => new()
    {
        ["code"] = Barcode, ["product_name"] = "Test product",
        ["nutrition_data_per"] = "100g",
        ["product_quantity"] = 500, ["product_quantity_unit"] = "ml",
        ["nutriments"] = nutriments
    };

    private static string Envelope(JObject product) => new JObject
    {
        ["status"] = "success_with_warnings",
        ["result"] = new JObject { ["id"] = "product_found" },
        ["product"] = product
    }.ToString();
}
