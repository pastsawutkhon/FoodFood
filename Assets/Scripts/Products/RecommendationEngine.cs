using System;
using System.Linq;
namespace FoodFood.Products
{
    [Serializable] public sealed class HealthProfile
    {
        public int age, goal, activity;
        public float height, weight;
        public bool Valid => age is >= 2 and <= 120 && height is >= 40 and <= 260 && weight is >= 3 and <= 500;
        public double Bmi => Valid ? weight / Math.Pow(height / 100d, 2) : double.NaN;
        public string Context => !Valid ? "เปรียบเทียบตามเป้าหมายได้โดยไม่ต้องมีโปรไฟล์" :
            age < 20 ? "อายุต่ำกว่า 20 ปี จึงไม่ใช้เกณฑ์ BMI ผู้ใหญ่" :
            $"BMI {Bmi:F1} · {(Bmi < 18.5 ? "ต่ำกว่าช่วงอ้างอิง" : Bmi < 25 ? "อยู่ในช่วงอ้างอิง" : Bmi < 30 ? "สูงกว่าช่วงอ้างอิง" : "อยู่ในช่วงอ้วนตามเกณฑ์ CDC")}\nBMI เป็นตัวคัดกรอง ควรพิจารณาร่วมกับข้อมูลสุขภาพอื่น";
    }

    public sealed class Recommendation
    {
        public string Basis, Summary, Tradeoff, SpokenTradeoff;
        public decimal?[] A, B;
        public int Focus, Winner;
        public bool Comparable;
    }

    public static class RecommendationEngine
    {
        public static readonly string[] Goals = { "ดูภาพรวม", "ลดน้ำตาล", "เน้นโปรตีน", "จัดการพลังงาน", "ลดโซเดียม" };
        public static readonly string[] Names = { "พลังงาน", "น้ำตาล", "โปรตีน", "โซเดียม", "ไขมัน" };
        public static readonly string[] Units = { "kcal", "ก.", "ก.", "มก.", "ก." };
        private static decimal?[] Values(NutrientValues v) => new[] { v.CaloriesKcal, v.SugarGrams, v.ProteinGrams, v.SodiumMilligrams, v.FatGrams };

        public static Recommendation Compare(ProductData a, ProductData b, int goal, bool servings)
        {
            var unit = a.Nutrition.Per100Unit;
            var result = new Recommendation {
                Comparable = servings ? a.Nutrition.PerServing.HasAny && b.Nutrition.PerServing.HasAny :
                    unit.HasValue && unit == b.Nutrition.Per100Unit,
                Basis = servings ? "ต่อหนึ่งหน่วยบริโภคตามฉลาก" : unit == QuantityUnit.Gram ? "ต่อ 100 กรัม" : "ต่อ 100 มล.",
                A = Values(servings ? a.Nutrition.PerServing : a.Nutrition.Per100),
                B = Values(servings ? b.Nutrition.PerServing : b.Nutrition.Per100),
                Focus = goal switch { 1 => 1, 2 => 2, 3 => 0, 4 => 3, _ => -1 }
            };
            if (!result.Comparable)
            {
                result.Basis = "ฐานเปรียบเทียบต่างกันหรือข้อมูลไม่ครบ";
                result.Summary = "ยังจัดอันดับไม่ได้ ลองเลือกสินค้าที่ใช้หน่วยเดียวกันหรือดูต่อหน่วยบริโภค";
                return result;
            }
            int i = result.Focus;
            if (i < 0) result.Summary = "ดูสารอาหารแต่ละรายการร่วมกัน หรือเลือกเป้าหมายเพื่อดูคำแนะนำเฉพาะด้าน";
            else if (!result.A[i].HasValue || !result.B[i].HasValue) result.Summary = "ข้อมูลสารอาหารสำหรับเป้าหมายนี้ไม่ครบ จึงยังจัดอันดับไม่ได้";
            else
            {
                int comparison = decimal.Compare(result.A[i].Value, result.B[i].Value);
                result.Winner = comparison == 0 ? 0 : (i == 2 ? comparison > 0 : comparison < 0) ? 1 : 2;
                result.Summary = result.Winner == 0 ? $"ทั้งสองชนิดมี{Names[i]}เท่ากัน {result.Basis}" :
                    $"สินค้า {(result.Winner == 1 ? "A" : "B")} มี{Names[i]}{(i == 2 ? "มากกว่า" : "น้อยกว่า")} {Difference(result,i)} {result.Basis}";
            }
            int other = -1;
            foreach (int j in new[] { 1, 2, 3, 0, 4 })
            {
                if (j == i || !result.A[j].HasValue || !result.B[j].HasValue || result.A[j] == result.B[j]) continue;
                if (other < 0) other = j;
                bool aPreferred = j == 2 ? result.A[j] > result.B[j] : result.A[j] < result.B[j];
                if (result.Winner > 0 && (result.Winner == 1) != aPreferred) { other = j; break; }
            }
            if (other >= 0)
            {
                bool aHigher = result.A[other] > result.B[other];
                bool describeA = result.Winner == 0 ? aHigher : result.Winner == 1;
                string relation = describeA == aHigher ? "มากกว่า" : "น้อยกว่า";
                result.SpokenTradeoff = $"อีกด้านหนึ่ง สินค้า {(describeA ? "A" : "B")} มี{Names[other]}{relation}";
                result.Tradeoff = $"{result.SpokenTradeoff} {Difference(result,other)}";
                if (result.Winner == 0) result.Tradeoff += " " + result.Basis;
            }
            return result;
        }
        private static string Difference(Recommendation r,int metric)
        {
            decimal delta = Math.Abs(r.A[metric].Value-r.B[metric].Value);
            string amount = delta < .001m ? "< 0.001" : delta.ToString("0.###");
            return amount + " " + Units[metric];
        }
    }
}
