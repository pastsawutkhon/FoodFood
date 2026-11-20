using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FoodFood.Products
{
    /// <summary>Shared barcode lookup and curated game catalog. Use on the Unity main thread.</summary>
    public sealed class ProductRepository
    {
        private static readonly TimeSpan NotFoundLifetime = TimeSpan.FromMinutes(5);
        private static ProductRepository shared;

        private readonly OpenFoodFactsService service;
        private readonly ProductCache disk;
        private readonly Dictionary<string, ProductLookupResult> memory = new();
        private readonly Dictionary<string, DateTimeOffset> notFoundUntil = new();
        private readonly Dictionary<string, Task<ProductLookupResult>> inFlight = new();
        private readonly Dictionary<string, ProductLookupResult> bundled = new();
        private readonly List<GameProduct> gamePool = new();

        public static ProductRepository Shared => shared ??= new ProductRepository(new OpenFoodFactsService(),
            Path.Combine(Application.persistentDataPath, "OpenFoodFacts", "cache-v1"));

        public ProductRepository(OpenFoodFactsService service, string cacheDirectory)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            disk = new ProductCache(Path.GetFullPath(cacheDirectory));
            LoadCuratedPool();
        }

        /// <summary>
        /// Looks up a product by GTIN. Cached records are used by default; refresh requests the latest API data.
        /// Offline mode uses local data only. Concurrent lookups for the same product share one request.
        /// </summary>
        public async Task<ProductLookupResult> FindByBarcodeAsync(string input, bool refresh = false, bool offlineOnly = false)
        {
            if (!ProductBarcode.TryParse(input, out string barcode, out string key))
                return new ProductLookupResult(ProductLookupStatus.InvalidBarcode);

            ProductLookupResult cached = FindCached(key);
            if (offlineOnly)
                return cached ?? FindBundled(key) ?? new ProductLookupResult(ProductLookupStatus.OfflineMiss);
            if (!refresh && cached != null)
                return cached;
            if (!refresh && notFoundUntil.TryGetValue(key, out var expiry) && expiry > DateTimeOffset.UtcNow)
                return new ProductLookupResult(ProductLookupStatus.NotFound);
            if (inFlight.TryGetValue(key, out var pending))
                return await pending;

            Task<ProductLookupResult> lookup = FetchAndStoreAsync(barcode, key, cached);
            inFlight.Add(key, lookup);
            try
            {
                return await lookup;
            }
            finally
            {
                inFlight.Remove(key);
            }
        }

        /// <summary>Returns the offline game catalog with simulated prices in THB per package.</summary>
        public IReadOnlyList<GameProduct> GetCuratedPool() => gamePool.AsReadOnly();

        private ProductLookupResult FindCached(string key)
        {
            if (memory.TryGetValue(key, out var hit))
                return hit.WithAccess(ProductAccess.MemoryCache);

            ProductLookupResult result = disk.Read(key);
            if (result != null)
                memory[key] = result;
            return result;
        }

        private ProductLookupResult FindBundled(string key) =>
            bundled.TryGetValue(key, out var result) ? result : null;

        private async Task<ProductLookupResult> FetchAndStoreAsync(string barcode, string key, ProductLookupResult cached)
        {
            ProductLookupResult result = await service.FetchAsync(barcode);
            if (result.Status == ProductLookupStatus.Success)
            {
                notFoundUntil.Remove(key);
                memory[key] = result;
                disk.Write(key, result);
                return result;
            }
            if (result.Status == ProductLookupStatus.NotFound)
            {
                notFoundUntil[key] = DateTimeOffset.UtcNow + NotFoundLifetime;
                memory.Remove(key);
                disk.Remove(key);
                return result;
            }

            ProductLookupResult fallback = cached ?? FindBundled(key);
            return fallback != null ? fallback.WithAccess(fallback.Access.Value, result.Status) : result;
        }

        private void LoadCuratedPool()
        {
            foreach (JObject entry in LoadArray("Products/OpenFoodFactsSnapshots").Children<JObject>())
            {
                if (entry["product"] is not JObject product ||
                    !ProductBarcode.TryParse(OpenFoodFactsJson.ReadText(product["code"]), out _, out var key))
                    continue;

                ProductLookupResult snapshot = ProductCache.ReadSnapshot(entry, key, ProductAccess.BundledCatalog);
                if (snapshot != null)
                    bundled.TryAdd(key, snapshot);
            }

            var seen = new HashSet<string>();
            foreach (JObject entry in LoadArray("Products/SimulatedPrices").Children<JObject>())
            {
                if (!ProductBarcode.TryParse(OpenFoodFactsJson.ReadText(entry["barcode"]), out _, out var key) ||
                    OpenFoodFactsJson.ReadDecimal(entry["simulatedPriceBaht"]) is not decimal price || price <= 0 ||
                    !bundled.TryGetValue(key, out var record) ||
                    string.IsNullOrEmpty(record.Product.Identity.Name) ||
                    !NutritionCalculator.Calculate(record.Product, new ProductAmount(1, QuantityUnit.Package)).IsComplete ||
                    !seen.Add(key))
                    continue;

                gamePool.Add(new GameProduct(record.Product, price));
            }
        }

        private static JArray LoadArray(string path)
        {
            TextAsset asset = Resources.Load<TextAsset>(path);
            try
            {
                if (asset != null && OpenFoodFactsJson.Parse(asset.text) is JArray contents)
                    return contents;
            }
            catch (JsonException error)
            {
                Debug.LogWarning($"Invalid catalog data at {path}. {error.Message}");
                return new JArray();
            }

            Debug.LogWarning($"Missing product catalog array at {path}.");
            return new JArray();
        }
    }
}
