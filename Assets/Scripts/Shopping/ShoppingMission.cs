using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace FoodFood.Shopping
{
    [Serializable] public sealed class ShopFood
    {
        public string id, name, category, unit;
        public int price, quantity, kcal, sugar, sodium, fat, protein;
    }

    public enum Metric { Cost, Sugar, Protein, Sodium, Energy, Fat, Categories }
    public sealed class Rule
    {
        public Metric Metric { get; }
        public int Min { get; }
        public int Max { get; }
        public Rule(Metric metric, int min, int max) { Metric = metric; Min = min; Max = max; }
        public bool Pass(int value) => value >= Min && value <= Max;
        public string Target => Min == 0 ? $"≤ {Max}" : Max == int.MaxValue ? $"≥ {Min}" : $"{Min}–{Max}";
    }

    public sealed class Mission
    {
        public int Seed, Difficulty, Count, Type;
        public ShopFood[] Options;
        public Rule[] Rules;
        public int Solutions;
        public static readonly string[] Titles = { "ประหยัดทุกบาท", "นักสืบน้ำตาล", "ตามหาโปรตีน", "ลดเค็มในตะกร้า",
            "พลังงานพอดี", "เลือกไขมันพอเหมาะ", "ตะกร้าหลากสี", "โจทย์ผสมประจำวัน" };
        public static readonly string[] Labels = { "ราคา (บาท)", "น้ำตาล (ก.)", "โปรตีน (ก.)", "โซเดียม (มก.)", "พลังงาน (kcal)", "ไขมัน (ก.)", "หมวดอาหาร" };
        public static readonly string[] Levels = { "ง่าย", "ปานกลาง", "ยาก" };

        public static int[] Totals(IEnumerable<ShopFood> items)
        {
            var values = new int[7];
            var categories = new HashSet<string>();
            foreach (var food in items)
            {
                values[0] += food.price; values[1] += food.sugar; values[2] += food.protein;
                values[3] += food.sodium; values[4] += food.kcal; values[5] += food.fat;
                categories.Add(food.category);
            }
            values[6] = categories.Count;
            return values;
        }

        public int Grade(ICollection<ShopFood> items, out int passed)
        {
            passed = 0;
            if (items.Count != Count || items.Distinct().Count() != Count || items.Any(x => !Options.Contains(x))) return -1;
            var totals = Totals(items);
            passed = Rules.Count(rule => rule.Pass(totals[(int)rule.Metric]));
            return Stars(passed, Rules.Length, Rules[0].Pass(totals[0]));
        }

        public static int Stars(int passed, int total, bool budget)
        {
            int stars = passed == total ? 3 : passed * 10 >= total * 6 ? 2 : passed * 10 >= total * 3 ? 1 : 0;
            return budget ? stars : Math.Min(1, stars);
        }

        public IEnumerable<ShopFood[]> Baskets()
        {
            for (int mask = 1; mask < (1 << Options.Length); mask++)
            {
                int bits = mask, count = 0;
                while (bits != 0) { bits &= bits - 1; count++; }
                if (count != Count) continue;
                yield return Options.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            }
        }
    }

    public static class MissionGenerator
    {
        public static ShopFood[] LoadCatalog() => JsonConvert.DeserializeObject<ShopFood[]>(Resources.Load<TextAsset>("FoodShopping/Catalog").text);

        public static Mission Generate(ShopFood[] catalog, int difficulty, int seed)
        {
            if (difficulty < 0 || difficulty > 2 || catalog.Length < 10) throw new ArgumentException("Invalid mission configuration.");
            var rng = new System.Random(seed);
            for (int attempt = 0; attempt < 32; attempt++)
            {
                var options = catalog.OrderBy(_ => rng.Next()).Take(7 + difficulty + (difficulty == 2 ? 1 : 0)).ToArray();
                int count = difficulty == 0 ? 1 : difficulty + rng.Next(1, 3);
                int type = rng.Next(8);
                var totals = Mission.Totals(options.Take(count));
                var rules = new List<Rule> { new Rule(Metric.Cost, 0, totals[0] + rng.Next(3, 16)) };
                Metric[] primary = { Metric.Energy, Metric.Sugar, Metric.Protein, Metric.Sodium, Metric.Energy, Metric.Fat,
                    count > 1 ? Metric.Categories : Metric.Protein, Metric.Sodium };
                int target = 2 + difficulty + rng.Next(difficulty == 2 ? 3 : 2);
                var order = new[] { primary[type] }.Concat(Enum.GetValues(typeof(Metric)).Cast<Metric>()
                    .Where(m => m != Metric.Cost && (count > 1 || m != Metric.Categories)).OrderBy(_ => rng.Next())).Distinct();
                foreach (Metric metric in order.Take(target - 1))
                {
                    int value = totals[(int)metric];
                    int slack = Math.Max(1, value / 5);
                    if (metric == Metric.Categories || metric == Metric.Protein)
                        rules.Add(new Rule(metric, Math.Max(1, value - (metric == Metric.Categories ? 0 : slack)), int.MaxValue));
                    else if (metric == Metric.Energy && type == 4)
                        rules.Add(new Rule(metric, Math.Max(1, value - slack), value + slack));
                    else if (metric == Metric.Energy && type == 7)
                        rules.Add(new Rule(metric, Math.Max(1, value - slack), int.MaxValue));
                    else rules.Add(new Rule(metric, 0, value + slack));
                }
                var mission = new Mission { Seed = seed, Difficulty = difficulty, Count = count, Type = type, Options = options, Rules = rules.ToArray() };
                if (Validate(mission))
                {
                    mission.Options = mission.Options.OrderBy(_ => rng.Next()).ToArray();
                    return mission;
                }
            }

            // Pick the least expensive baskets and derive permissive nutrition bounds.
            var fallback = new Mission { Seed = seed, Difficulty = difficulty, Count = difficulty + 1, Type = 0,
                Options = catalog.OrderBy(_ => rng.Next()).Take(7 + difficulty).ToArray() };
            var costs = fallback.Baskets().Select(x => Mission.Totals(x)[0]).OrderBy(x => x).ToArray();
            fallback.Rules = new[] { new Rule(Metric.Cost, 0, costs[costs.Length / 2]),
                new Rule(Metric.Sugar, 0, fallback.Count * fallback.Options.Max(x => x.sugar)),
                new Rule(Metric.Sodium, 0, fallback.Count * fallback.Options.Max(x => x.sodium)),
                new Rule(Metric.Fat, 0, fallback.Count * fallback.Options.Max(x => x.fat)) }.Take(2 + difficulty).ToArray();
            if (!Validate(fallback)) throw new InvalidOperationException("Catalog cannot supply a balanced fallback.");
            return fallback;
        }

        private static bool Validate(Mission mission)
        {
            int baskets = 0, solutions = 0;
            foreach (var basket in mission.Baskets())
            {
                baskets++;
                if (mission.Grade(basket, out _) == 3) solutions++;
            }
            mission.Solutions = solutions;
            return solutions >= 2 && solutions < baskets;
        }
    }
}
