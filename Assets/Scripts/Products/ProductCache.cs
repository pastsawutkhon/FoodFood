using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace FoodFood.Products
{
    internal sealed class ProductCache
    {
        private readonly string directory;

        internal ProductCache(string directory)
        {
            this.directory = directory;
        }

        internal ProductLookupResult Read(string key)
        {
            string path = Path.Combine(directory, key + ".json");
            try
            {
                if (File.Exists(path) && OpenFoodFactsJson.Parse(File.ReadAllText(path)) is JObject entry)
                    return ReadSnapshot(entry, key, ProductAccess.DiskCache);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                Debug.LogWarning($"Skipped product cache entry {key}. {error.Message}");
            }
            return null;
        }

        internal void Write(string key, ProductLookupResult result)
        {
            string path = Path.Combine(directory, key + ".json");
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var contents = new JObject
            {
                ["retrievedAtUtc"] = result.Product.Source.RetrievedAtUtc.ToString("O", CultureInfo.InvariantCulture),
                ["product"] = result.Snapshot
            };

            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(temporary, contents.ToString(Formatting.None));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save product {key} to disk. {error.Message}");
            }
            finally
            {
                DeleteFile(temporary);
            }
        }

        internal void Remove(string key) => DeleteFile(Path.Combine(directory, key + ".json"));

        private static void DeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not remove product cache file. {error.Message}");
            }
        }

        internal static ProductLookupResult ReadSnapshot(JObject entry, string expectedKey, ProductAccess access)
        {
            if (entry["product"] is not JObject snapshot ||
                !DateTimeOffset.TryParseExact(OpenFoodFactsJson.ReadText(entry["retrievedAtUtc"]), "O",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset fetchedAt))
                return null;

            ProductData product = OpenFoodFactsJson.ReadProduct(snapshot, expectedKey, fetchedAt);
            return product == null ? null
                : new ProductLookupResult(ProductLookupStatus.Success, product, access, snapshot);
        }
    }
}
