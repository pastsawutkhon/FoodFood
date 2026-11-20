# FoodFood product data

Open **ProductAPITest** and enter Play Mode. The scene opens with a real barcode. Select **ค้นหา** to look it up, then try another GTIN. The data source below the nutrition table indicates whether the record came from the API, the local cache, or the bundled catalog.

## Data and calculations

- `ProductRepository.Shared.FindByBarcodeAsync` is the barcode entry point for FoodCompare and future scanners. A normal lookup uses the memory or disk cache first. `refresh: true` requests a fresh record and can fall back to saved data on service errors. `offlineOnly: true` skips the network completely.
- `NutritionCalculator.Calculate` accepts grams, milliliters, servings, or packages. `TotalBasket` returns totals in kcal and grams. Unknown values remain null and make the corresponding basket total unknown. Use a matching physical unit for per-100 comparisons. Ambiguous or incompatible quantities return missing values because product density is unavailable.
- Available Open Food Facts per-serving values are used directly. When only one basis is available, the calculator derives the other from the serving size only if the units are compatible. Package quantity is tracked independently.
- FoodCompare can recover six previously verified records from its bundled snapshots. The legacy `GetCuratedPool()` interface remains available to existing callers. FoodShopping uses its separate 36-item fictional catalog in `Assets/Resources/FoodShopping/Catalog.json` and runs fully offline.

## Open Food Facts attribution

`Assets/Resources/Products/OpenFoodFactsSnapshots.json` contains selected fields from [Open Food Facts](https://world.openfoodfacts.org/), retrieved on November 20, 2026. Each record includes its barcode and retrieval timestamp. The extracted product data is available under the [Open Database License (ODbL) 1.0](https://opendatacommons.org/licenses/odbl/1-0/). See the [Open Food Facts terms of use](https://world.openfoodfacts.org/terms-of-use).

`Assets/Resources/Products/SimulatedPrices.json` contains fictional game prices. Those entries are maintained separately from the Open Food Facts data.

The client uses the [v3 product endpoint](https://openfoodfacts.github.io/documentation/docs/Product-Opener/v3/products/get-api-v3-product-code/), identifies the project in the User-Agent, and spaces requests at least 4.1 seconds apart to stay within the [product lookup rate limit](https://openfoodfacts.github.io/documentation/docs/Product-Opener/api/#rate-limits).
