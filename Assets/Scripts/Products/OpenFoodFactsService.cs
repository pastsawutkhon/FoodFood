using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace FoodFood.Products
{
    public enum ProductLookupStatus
    {
        Success, InvalidBarcode, NotFound, OfflineMiss, Timeout, NetworkError, RateLimited, HttpError, InvalidResponse
    }

    public enum ProductAccess { Live, MemoryCache, DiskCache, BundledCatalog }

    public sealed class ProductLookupResult
    {
        public ProductLookupStatus Status { get; }
        public ProductData Product { get; }
        public ProductAccess? Access { get; }
        public ProductLookupStatus? RefreshFailure { get; }
        internal JObject Snapshot { get; }

        internal ProductLookupResult(ProductLookupStatus status, ProductData product = null,
            ProductAccess? access = null, JObject snapshot = null, ProductLookupStatus? refreshFailure = null)
        {
            Status = status;
            Product = product;
            Access = access;
            Snapshot = snapshot;
            RefreshFailure = refreshFailure;
        }

        internal ProductLookupResult WithAccess(ProductAccess access, ProductLookupStatus? refreshFailure = null) =>
            new(ProductLookupStatus.Success, Product, access, Snapshot, refreshFailure);
    }

    /// <summary>Client for the public barcode read endpoint. Call from Unity's main thread.</summary>
    public sealed class OpenFoodFactsService
    {
        public const string DefaultBaseUrl = "https://world.openfoodfacts.org/api/v3";
        public const string UserAgent = "FoodFood-FoodCompare/1.0 (https://github.com/pastsawutkhon/FoodFood)";

        private const string Fields = "code,product_name,brands,image_front_small_url,quantity,product_quantity,product_quantity_unit," +
            "serving_size,serving_quantity,serving_quantity_unit,nutrition_data_per,no_nutrition_data,nutriments";

        // Official allowance is 15 product reads per minute per IP.
        private static readonly TimeSpan RequestSpacing = TimeSpan.FromMilliseconds(4100);
        private static readonly SemaphoreSlim RequestSlot = new(1, 1);
        private static readonly Stopwatch RateClock = Stopwatch.StartNew();
        private static TimeSpan nextRequest;
        private static TimeSpan cooldownUntil;

        private readonly string baseUrl;
        private readonly int timeoutSeconds;

        public OpenFoodFactsService(string baseUrl = DefaultBaseUrl, int timeoutSeconds = 12)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttps && !(baseUri.Scheme == Uri.UriSchemeHttp && baseUri.IsLoopback)) ||
                !string.IsNullOrEmpty(baseUri.Query) || !string.IsNullOrEmpty(baseUri.Fragment))
                throw new ArgumentException("Enter an HTTPS API URL or an HTTP loopback URL.", nameof(baseUrl));
            if (timeoutSeconds < 1)
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));

            this.baseUrl = baseUri.AbsoluteUri.TrimEnd('/');
            this.timeoutSeconds = timeoutSeconds;
        }

        public async Task<ProductLookupResult> FetchAsync(string input, CancellationToken cancellationToken = default)
        {
            if (!ProductBarcode.TryParse(input, out string barcode, out string key))
                return new ProductLookupResult(ProductLookupStatus.InvalidBarcode);

            await RequestSlot.WaitAsync(cancellationToken);
            try
            {
                if (RateClock.Elapsed < cooldownUntil)
                    return new ProductLookupResult(ProductLookupStatus.RateLimited);

                TimeSpan delay = nextRequest - RateClock.Elapsed;
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                nextRequest = RateClock.Elapsed + RequestSpacing;
                return await SendAsync(barcode, key, cancellationToken);
            }
            finally
            {
                RequestSlot.Release();
            }
        }

        private async Task<ProductLookupResult> SendAsync(string barcode, string key, CancellationToken cancellationToken)
        {
            using var request = UnityWebRequest.Get($"{baseUrl}/product/{barcode}?fields={Fields}");
            request.SetRequestHeader("User-Agent", UserAgent);
            request.SetRequestHeader("Accept", "application/json");
            request.timeout = timeoutSeconds;
            request.redirectLimit = 0;

            UnityWebRequestAsyncOperation operation;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (InvalidOperationException)
            {
                return new ProductLookupResult(ProductLookupStatus.NetworkError);
            }

            try
            {
                while (!operation.isDone)
                    await Awaitable.NextFrameAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                request.Abort();
                throw;
            }

            if (request.responseCode == 404)
                return new ProductLookupResult(ProductLookupStatus.NotFound);
            if (request.responseCode is 429 or 503)
            {
                string retryAfter = request.GetResponseHeader("Retry-After");
                cooldownUntil = RateClock.Elapsed + GetCooldown(retryAfter);
                return new ProductLookupResult(request.responseCode == 429
                    ? ProductLookupStatus.RateLimited : ProductLookupStatus.HttpError);
            }
            if (request.result == UnityWebRequest.Result.ConnectionError)
            {
                bool timedOut = request.error?.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    request.error?.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0;
                return new ProductLookupResult(timedOut ? ProductLookupStatus.Timeout : ProductLookupStatus.NetworkError);
            }
            if (request.result != UnityWebRequest.Result.Success || request.responseCode is < 200 or >= 300)
                return new ProductLookupResult(ProductLookupStatus.HttpError);

            return ReadResponse(request.downloadHandler.text, key, DateTimeOffset.UtcNow);
        }

        internal static ProductLookupResult ReadResponse(string json, string key, DateTimeOffset fetchedAt)
        {
            try
            {
                if (OpenFoodFactsJson.Parse(json) is JObject response && response["result"] is JObject result)
                {
                    string id = OpenFoodFactsJson.ReadText(result["id"]);
                    if (id == "product_not_found")
                        return new ProductLookupResult(ProductLookupStatus.NotFound);

                    if (id == "product_found" && response["product"] is JObject snapshot &&
                        OpenFoodFactsJson.ReadProduct(snapshot, key, fetchedAt) is ProductData product)
                    {
                        return new ProductLookupResult(ProductLookupStatus.Success, product, ProductAccess.Live, snapshot);
                    }
                }
            }
            catch (JsonException)
            {
                // An invalid response never enters the product cache.
            }
            return new ProductLookupResult(ProductLookupStatus.InvalidResponse);
        }

        private static TimeSpan GetCooldown(string retryAfter)
        {
            if (int.TryParse(retryAfter, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds))
                return TimeSpan.FromSeconds(Math.Max((int)RequestSpacing.TotalSeconds + 1, seconds));
            if (DateTimeOffset.TryParse(retryAfter, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            {
                TimeSpan delay = date - DateTimeOffset.UtcNow;
                if (delay > RequestSpacing)
                    return delay;
            }
            return TimeSpan.FromMinutes(1);
        }
    }
}
