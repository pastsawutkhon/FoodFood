using System;

namespace FoodFood.LocalAI
{
    /// <summary>A snapshot of two game-owned values for the same nutrient, unit and basis.</summary>
    public sealed class NutritionComparison
    {
        public string Nutrient { get; }
        public string Unit { get; }
        public string Basis { get; }
        public string FirstFood { get; }
        public decimal FirstValue { get; }
        public string SecondFood { get; }
        public decimal SecondValue { get; }
        public int Order { get; }

        public NutritionComparison(
            string nutrient, string unit, string basis,
            string firstFood, decimal firstValue, string secondFood, decimal secondValue)
        {
            Nutrient = RequireLabel(nutrient, nameof(nutrient));
            Unit = RequireLabel(unit, nameof(unit));
            Basis = RequireLabel(basis, nameof(basis));
            FirstFood = RequireLabel(firstFood, nameof(firstFood));
            SecondFood = RequireLabel(secondFood, nameof(secondFood));

            if (firstValue < 0)
                throw new ArgumentOutOfRangeException(nameof(firstValue), "Nutrition values must be non-negative.");
            if (secondValue < 0)
                throw new ArgumentOutOfRangeException(nameof(secondValue), "Nutrition values must be non-negative.");

            FirstValue = firstValue;
            SecondValue = secondValue;
            Order = firstValue.CompareTo(secondValue);
        }

        public string FormatFacts()
        {
            string comparison = Order > 0 ? ">" : Order < 0 ? "<" : "=";
            return FormattableString.Invariant(
                $"{Nutrient} ({Basis})\n{FirstFood} {FirstValue:G29} {Unit} {comparison} {SecondFood} {SecondValue:G29} {Unit}");
        }

        internal string FormatThaiExplanation()
        {
            string comparison = Order > 0 ? "มากกว่า" : Order < 0 ? "น้อยกว่า" : "เท่ากับ";
            return $"{FirstFood}มี{Nutrient}{comparison}{SecondFood} เมื่อใช้ฐานการเปรียบเทียบเดียวกัน ({Basis})";
        }

        private static string RequireLabel(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Enter a non-empty label.", name);

            return value.Trim();
        }
    }
}
