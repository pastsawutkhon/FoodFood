using System.Collections.Generic;
using UnityEngine;
using ZXing;
using ZXing.Common;

namespace FoodFood.Products
{
    public sealed class BarcodeFrameDecoder
    {
        private readonly BarcodeReaderGeneric reader = new()
        {
            AutoRotate = true,
            Options = new DecodingOptions
            {
                TryHarder = true,
                PossibleFormats = new List<BarcodeFormat>
                {
                    BarcodeFormat.EAN_13, BarcodeFormat.EAN_8, BarcodeFormat.UPC_A, BarcodeFormat.ITF
                }
            }
        };

        public string Decode(Color32[] pixels, int width, int height)
        {
            var luminance = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
                luminance[i] = (byte)((pixels[i].r * 77 + pixels[i].g * 150 + pixels[i].b * 29) >> 8);

            string code = reader.Decode(luminance, width, height, RGBLuminanceSource.BitmapFormat.Gray8)?.Text;
            return ProductBarcode.IsValid(code) ? code : null;
        }
    }
}
