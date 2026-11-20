using System.Globalization;
using FoodFood.Products;
using UnityEngine;
using UnityEngine.UI;

namespace FoodFood
{
    public sealed class ProductAPITestView : MonoBehaviour
    {
        [SerializeField] private InputField barcodeInput;
        [SerializeField] private Button searchButton;
        [SerializeField] private Text status;
        [SerializeField] private Text productName;
        [SerializeField] private Text brand;
        [SerializeField] private Text quantities;
        [SerializeField] private Text per100Heading;
        [SerializeField] private Text per100Values;
        [SerializeField] private Text servingValues;
        [SerializeField] private Text source;
        [SerializeField] private Text[] thaiLabels;

        private Font thaiFont;

        private void Awake()
        {
            thaiFont = Font.CreateDynamicFontFromOSFont(new[] { "Leelawadee UI", "Tahoma" }, 24);
            if (thaiFont != null)
            {
                foreach (Text label in thaiLabels)
                    label.font = thaiFont;
            }
        }

        private void OnDestroy()
        {
            if (thaiFont != null)
                Destroy(thaiFont);
        }

        public async void Search()
        {
            if (!searchButton.interactable)
                return;

            string barcode = barcodeInput.text;
            ClearProduct();
            if (!ProductBarcode.IsValid(barcode))
            {
                status.text = Message(ProductLookupStatus.InvalidBarcode);
                return;
            }

            searchButton.interactable = false;
            barcodeInput.interactable = false;
            status.text = "กำลังค้นหาข้อมูลจาก Open Food Facts…";

            try
            {
                ProductLookupResult result = await ProductRepository.Shared.FindByBarcodeAsync(barcode);
                if (this == null)
                    return;

                if (result.Product == null)
                    status.text = Message(result.Status);
                else
                    ShowProduct(result);
            }
            finally
            {
                if (this != null)
                {
                    searchButton.interactable = true;
                    barcodeInput.interactable = true;
                }
            }
        }

        private void ClearProduct()
        {
            productName.text = brand.text = quantities.text = source.text = string.Empty;
            per100Heading.text = "ต่อ 100 หน่วย";
            per100Values.text = servingValues.text = FormatNutrients(default);
        }

        private void ShowProduct(ProductLookupResult result)
        {
            ProductData product = result.Product;
            productName.text = product.Identity.Name ?? "ไม่ระบุชื่อสินค้า";
            brand.text = $"{product.Identity.Brand ?? "ไม่ระบุแบรนด์"}  •  {product.Identity.Barcode}";
            quantities.text = $"หนึ่งหน่วยบริโภค  {FormatSize(product.Quantities.ServingLabel, product.Quantities.Serving)}\n" +
                $"ปริมาณบรรจุ  {FormatSize(product.Quantities.PackageLabel, product.Quantities.Package)}";

            per100Heading.text = product.Nutrition.Per100Unit switch
            {
                QuantityUnit.Gram => "ต่อ 100 กรัม",
                QuantityUnit.Milliliter => "ต่อ 100 มล.",
                _ => "ฐานต่อ 100 ไม่ชัดเจน"
            };
            per100Values.text = FormatNutrients(product.Nutrition.Per100);
            servingValues.text = FormatNutrients(product.Nutrition.PerServing);

            string access = result.Access switch
            {
                ProductAccess.Live => "ข้อมูลออนไลน์",
                ProductAccess.MemoryCache or ProductAccess.DiskCache => "แคชในเครื่อง",
                _ => "ชุดข้อมูลออฟไลน์"
            };
            string retrieved = product.Source.RetrievedAtUtc.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            source.text = $"{product.Source.Name} · {access}\nบันทึกข้อมูลเมื่อ {retrieved}";

            status.text = result.RefreshFailure.HasValue
                ? $"{Message(result.RefreshFailure.Value)} แสดงข้อมูลที่บันทึกไว้"
                : product.Validation switch
                {
                    NutritionValidation.Complete => "พบสินค้า",
                    NutritionValidation.Partial => "พบสินค้า · ข้อมูลโภชนาการไม่ครบ",
                    _ => "พบสินค้า · ไม่มีข้อมูลโภชนาการ"
                };
        }

        private static string FormatNutrients(NutrientValues values)
        {
            return $"{FormatNumber(values.CaloriesKcal)}\n{FormatNumber(values.ProteinGrams)}\n" +
                $"{FormatNumber(values.SugarGrams)}\n{FormatNumber(values.FatGrams)}\n{FormatNumber(values.SaltGrams)}";
        }

        private static string FormatNumber(decimal? value) =>
            value?.ToString("0.######", CultureInfo.InvariantCulture) ?? "—";

        private static string FormatSize(string label, ProductAmount? size)
        {
            if (!string.IsNullOrEmpty(label))
                return label;
            if (!size.HasValue)
                return "ไม่ระบุ";

            return $"{FormatNumber(size.Value.Value)} {(size.Value.Unit == QuantityUnit.Gram ? "กรัม" : "มล.")}";
        }

        private static string Message(ProductLookupStatus lookupStatus) => lookupStatus switch
        {
            ProductLookupStatus.InvalidBarcode => "บาร์โค้ดไม่ถูกต้อง ตรวจสอบตัวเลขบนฉลาก",
            ProductLookupStatus.NotFound => "ไม่พบสินค้าสำหรับบาร์โค้ดนี้",
            ProductLookupStatus.OfflineMiss => "ไม่มีข้อมูลที่บันทึกไว้สำหรับสินค้านี้",
            ProductLookupStatus.Timeout => "หมดเวลารอข้อมูลจาก Open Food Facts",
            ProductLookupStatus.NetworkError => "เชื่อมต่อ Open Food Facts ไม่ได้",
            ProductLookupStatus.RateLimited => "ส่งคำขอถี่เกินไป โปรดลองใหม่ภายหลัง",
            ProductLookupStatus.InvalidResponse => "ข้อมูลที่ได้รับจาก Open Food Facts ไม่ถูกต้อง",
            _ => "Open Food Facts ไม่พร้อมให้บริการ"
        };
    }
}
