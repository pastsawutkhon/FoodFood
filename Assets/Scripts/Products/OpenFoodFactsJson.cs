using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FoodFood.Products.Tests")]

namespace FoodFood.Products
{
    public static class ProductBarcode
    {
        /// <summary>Validates EAN-8, UPC-A, EAN-13 and GTIN-14 with their GS1 check digit.</summary>
        public static bool IsValid(string input) => TryParse(input, out _, out _);

        internal static bool TryParse(string input, out string barcode, out string key)
        {
            barcode = input?.Trim();
            key = null;
            if (barcode?.Length is not (8 or 12 or 13 or 14))
                return false;

            int sum = 0;
            int weight = 1;
            for (int i = barcode.Length - 1; i >= 0; i--)
            {
                int digit = barcode[i] - '0';
                if (digit < 0 || digit > 9)
                    return false;
                sum += digit * weight;
                weight = 4 - weight;
            }

            if (sum % 10 != 0 || (key = barcode.TrimStart('0')).Length == 0)
                return false;

            // Leading zeros in UPC-A/GTIN representations do not change product identity.
            return true;
        }
    }

    internal static class OpenFoodFactsJson
    {
        private static readonly Regex SimpleSizeLabel = new(
            @"^(?<number>[0-9]+(?:[.,][0-9]{1,2})?)\s*(?<unit>mg|kg|g|ml|cl|dl|l)\s*[e℮]?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static JToken Parse(string json)
        {
            using var reader = new JsonTextReader(new StringReader(json))
            {
                FloatParseHandling = FloatParseHandling.Decimal,
                DateParseHandling = DateParseHandling.None
            };
            JToken value = JToken.ReadFrom(reader);
            if (reader.Read())
                throw new JsonReaderException("Unexpected content after JSON.");
            return value;
        }

        internal static decimal? ReadDecimal(JToken token)
        {
            string raw = token?.Type switch
            {
                JTokenType.String => (string)token,
                JTokenType.Integer or JTokenType.Float => token.ToString(Formatting.None),
                _ => null
            };
            return decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal result)
                ? result : null;
        }

        internal static ProductData ReadProduct(JObject apiProduct, string expectedKey, DateTimeOffset retrievedAtUtc)
        {
            string code = ReadText(apiProduct["code"]);
            if (!ProductBarcode.TryParse(code, out string barcode, out string actualKey) || actualKey != expectedKey)
                return null;

            var identity = new ProductIdentity(barcode, ReadText(apiProduct["product_name"]), ReadText(apiProduct["brands"]));
            identity.ImageUrl = ReadText(apiProduct["image_front_small_url"]);
            string servingLabel = ReadText(apiProduct["serving_size"]);
            string packageLabel = ReadText(apiProduct["quantity"]);
            var quantities = new ProductQuantities(
                servingLabel, ReadAmount(apiProduct["serving_quantity"], apiProduct["serving_quantity_unit"], servingLabel),
                packageLabel, ReadAmount(apiProduct["product_quantity"], apiProduct["product_quantity_unit"], packageLabel));
            var nutrients = apiProduct["nutriments"] as JObject ?? new JObject();
            string basis = ReadText(apiProduct["nutrition_data_per"]);
            var raw = new RawNutritionData(basis, ReadText(apiProduct["no_nutrition_data"]) == "on",
                nutrients.ToString(Formatting.None));

            return new ProductData(identity, quantities, raw,
                NutritionCalculator.Normalize(raw, nutrients, quantities), new ProductSource(barcode, retrievedAtUtc));
        }

        internal static string ReadText(JToken token)
        {
            string text = token?.Type == JTokenType.String ? ((string)token).Trim() : null;
            return string.IsNullOrEmpty(text) ? null : text;
        }

        private static ProductAmount? ReadAmount(JToken amount, JToken unit, string label)
        {
            ProductAmount? structured = NormalizeAmount(ReadDecimal(amount), ReadText(unit));
            if (structured.HasValue || string.IsNullOrEmpty(label))
                return structured;

            // Only use simple, unambiguous labels as a fallback. Multipacks, ranges and
            // count-based units require the structured API quantity.
            Match match = SimpleSizeLabel.Match(label);
            return match.Success && decimal.TryParse(match.Groups["number"].Value.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value)
                ? NormalizeAmount(value, match.Groups["unit"].Value) : null;
        }

        private static ProductAmount? NormalizeAmount(decimal? amount, string unit)
        {
            if (amount is not decimal value || value <= 0 || value > 1_000_000)
                return null;

            ProductAmount? normalized = unit?.ToLowerInvariant() switch
            {
                "mg" => new ProductAmount(value / 1000m, QuantityUnit.Gram),
                "g" => new ProductAmount(value, QuantityUnit.Gram),
                "kg" => new ProductAmount(value * 1000m, QuantityUnit.Gram),
                "ml" => new ProductAmount(value, QuantityUnit.Milliliter),
                "cl" => new ProductAmount(value * 10m, QuantityUnit.Milliliter),
                "dl" => new ProductAmount(value * 100m, QuantityUnit.Milliliter),
                "l" => new ProductAmount(value * 1000m, QuantityUnit.Milliliter),
                _ => null
            };

            return normalized?.Value is >= 0.001m and <= 1_000_000m ? normalized : null;
        }
    }
}
