using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace FoodFood.Shopping
{
    [Serializable] public sealed class ShopFood
    {
        public string id, name, category, group, tag, unit;
        public bool Matches(string role) => group == role || tag == role;
        public int[] markets;
        public int price, quantity, kcal, sugar, sodium, fat, protein;
    }

    public enum Metric { Cost, Sugar, Protein, Sodium, Energy, Fat, Categories, Pieces, Group }
    public sealed class Rule
    {
        public Metric Metric { get; }
        public int Min { get; }
        public int Max { get; }
        public string Group { get; }
        public Rule(Metric metric, int min, int max, string group = null)
        {
            Metric = metric; Min = min; Max = max; Group = group;
        }
        public bool Pass(int value) => value >= Min && value <= Max;
        public string Label => Group ?? Mission.Labels[(int)Metric];
        public string Target => Min == Max ? Min.ToString() : Min == 0 ? $"≤ {Max}" : Max == int.MaxValue ? $"≥ {Min}" : $"{Min}–{Max}";
        public int Value(ICollection<ShopFood> foods, int[] totals) => Metric == Metric.Group
            ? foods.Count(f => f.Matches(Group)) : totals[(int)Metric];
    }

    public sealed class Mission
    {
        public int Seed, Difficulty, Count, Type, Market;
        public ShopFood[] Options;
        public Rule[] Rules;
        public string Title;
        public static readonly string[] Labels = { "ราคา ฿", "น้ำตาล ก.", "โปรตีน ก.", "โซเดียม มก.", "พลังงาน kcal", "ไขมัน ก.", "หมวดอาหาร", "จำนวนชิ้น" };
        public static readonly string[] Levels = { "ง่าย", "ปานกลาง", "ยาก" };
        public static int[] Totals(IEnumerable<ShopFood> items)
        {
            var values = new int[8];
            var groups = new HashSet<string>();
            foreach (var f in items)
            {
                values[0] += f.price; values[1] += f.sugar; values[2] += f.protein;
                values[3] += f.sodium; values[4] += f.kcal; values[5] += f.fat;
                groups.Add(f.group); values[7]++;
            }
            values[6] = groups.Count;
            return values;
        }
        public int Grade(ICollection<ShopFood> items, out int passed)
        {
            passed = 0;
            if (items.Count == 0 || items.Distinct().Count() != items.Count || items.Any(x => !Options.Contains(x))) return -1;
            var totals = Totals(items);
            passed = Rules.Count(r => r.Pass(r.Value(items,totals)));
            return Stars(passed, Rules.Length, Rules[0].Pass(totals[0]));
        }
        public static int Stars(int passed,int total,bool budget)
        {
            int stars = passed == total ? 3 : passed * 10 >= total * 6 ? 2 : passed * 10 >= total * 3 ? 1 : 0;
            return budget ? stars : Math.Min(1, stars);
        }
        public IEnumerable<ShopFood[]> Baskets()
        {
            var indexes = Enumerable.Range(0, Count).ToArray();
            while (true)
            {
                yield return indexes.Select(i => Options[i]).ToArray();
                int i = Count - 1;
                while (i >= 0 && indexes[i] == Options.Length - Count + i) i--;
                if (i < 0) yield break;
                indexes[i]++;
                for (int j = i+1; j < Count; j++) indexes[j] = indexes[j-1]+1;
            }
        }
    }

    public static class MissionGenerator
    {
        public static readonly string[] Markets = { "หน้าโรงเรียน", "ตลาดเช้า", "โรงอาหารมหาวิทยาลัย", "ร้านสะดวกซื้อ", "ถนนคนเดิน", "ศูนย์อาหารในห้าง", "เบเกอรีและคาเฟ่", "ตลาดสด" };
        // Each brief pairs two roles that can actually be bought at its venue.
        private static readonly (string title,string first,string second,Metric focus)[][] Briefs = {
            new[]{("ค่าขนมหลังเลิกเรียน","ของกินเล่น","เครื่องดื่ม",Metric.Sugar),("ของว่างก่อนซ้อม","ของกินเล่น","ผลไม้",Metric.Energy),("ขนมแบ่งเพื่อน","ของหวาน","ของกินเล่น",Metric.Sodium)},
            new[]{("มื้อเช้าก่อนขึ้นรถ","เมนูข้าว","เครื่องดื่ม",Metric.Protein),("หิ้วของฝากกลับบ้าน","ของหวาน","ผลไม้",Metric.Sugar),("กับข้าวเช้านี้","กับข้าว","เมนูข้าว",Metric.Sodium)},
            new[]{("พักเที่ยงก่อนเข้าแล็บ","เมนูข้าว","ผลไม้",Metric.Protein),("ชามเส้นหลังเลิกคลาส","เมนูเส้น","เครื่องดื่ม",Metric.Sodium),("ข้าวราดกับข้าว","กับข้าว","เมนูข้าว",Metric.Fat)},
            new[]{("เสบียงบนรถทัวร์","ของกินเล่น","เครื่องดื่ม",Metric.Sodium),("พักเวรดึก","เมนูข้าว","เครื่องดื่ม",Metric.Protein),("ของฝากระหว่างทาง","ของหวาน","ผลไม้",Metric.Sugar)},
            new[]{("เดินชิมกับเพื่อน","ของกินเล่น","ของหวาน",Metric.Fat),("ดับร้อนกลางตลาด","ผลไม้","เครื่องดื่ม",Metric.Sugar),("แวะร้านเส้น","เมนูเส้น","ของกินเล่น",Metric.Sodium)},
            new[]{("บัตรอาหารใบเดียว","เมนูข้าว","เมนูเส้น",Metric.Energy),("จานหลักกับของหวาน","กับข้าว","ของหวาน",Metric.Sugar),("เติมแรงหลังเดินห้าง","เมนูข้าว","เครื่องดื่ม",Metric.Protein)},
            new[]{("พักบ่ายที่คาเฟ่","ของหวาน","เครื่องดื่ม",Metric.Sugar),("อาหารเช้าริมหน้าต่าง","ของกินเล่น","เครื่องดื่ม",Metric.Energy),("บรันช์กับเพื่อน","กับข้าว","ของกินเล่น",Metric.Protein)},
            new[]{("ซื้อของทำแกงจืด","ผักแกงจืด","โปรตีนแกงจืด",Metric.Protein),("ผักและผลไม้เข้าครัว","ผัก","ผลไม้",Metric.Categories),("เตรียมมื้อเย็นกับผลไม้","วัตถุดิบโปรตีน","ผลไม้",Metric.Fat)}
        };
        public static ShopFood[] LoadCatalog() => JsonConvert.DeserializeObject<ShopFood[]>(Resources.Load<TextAsset>("FoodShopping/Catalog").text);
        public static Mission Generate(ShopFood[] catalog, int difficulty, int seed) =>
            Generate(catalog,difficulty,seed,new System.Random(seed).Next(Markets.Length));

        public static Mission Generate(ShopFood[] catalog,int difficulty,int seed,int market)
        {
            if (difficulty < 0 || difficulty > 2 || market < 0 || market >= Markets.Length) throw new ArgumentOutOfRangeException();
            var rng = new System.Random(seed);
            var stock = catalog.Where(f => f.markets.Contains(market)).OrderBy(_ => rng.Next()).ToArray();
            int type = rng.Next(Briefs[market].Length);
            var brief = Briefs[market][type];
            int count = difficulty + 2;
            // Reserve two distinct winning baskets differing by one item, and a losing
            // basket without the required first food group. This avoids a search over 24 cards.
            var pair = stock.Where(f => f.Matches(brief.first)).Take(2).ToArray();
            var second = stock.First(f => f.Matches(brief.second));
            var extras = stock.Except(pair).Where(f => f != second).Take(count-2).ToArray();
            var a = Mission.Totals(extras.Concat(new[]{pair[0],second}));
            var b = Mission.Totals(extras.Concat(new[]{pair[1],second}));
            var reserved = pair.Concat(new[]{second}).Concat(extras)
                .Concat(stock.Where(f => !f.Matches(brief.first)).Take(count)).Distinct();
            int size = new[]{10,16,24}[difficulty];
            var options = reserved.Concat(stock).Distinct().Take(size).OrderBy(_ => rng.Next()).ToArray();
            var rules = new List<Rule> {
                new Rule(Metric.Cost,0,Math.Max(a[0],b[0])+rng.Next(0,3)*5),
                new Rule(Metric.Pieces,count,count),
                new Rule(Metric.Group,1,int.MaxValue,brief.first), new Rule(Metric.Group,1,int.MaxValue,brief.second)
            };
            var metrics = new[]{brief.focus}.Concat(new[]{Metric.Sugar,Metric.Fat,Metric.Sodium,Metric.Protein,Metric.Energy}
                .OrderBy(_ => rng.Next())).Distinct().Take(1+difficulty);
            foreach (var metric in metrics)
            {
                int i=(int)metric, low=Math.Min(a[i],b[i]), high=Math.Max(a[i],b[i]);
                if(metric==Metric.Protein || metric==Metric.Categories) rules.Add(new Rule(metric,low,int.MaxValue));
                else if(metric==Metric.Energy) rules.Add(new Rule(metric,Math.Max(1,low-low/6),high+high/6));
                else rules.Add(new Rule(metric,0,high));
            }
            return new Mission{Seed=seed,Difficulty=difficulty,Market=market,Type=type,Title=brief.title,Count=count,Options=options,Rules=rules.ToArray()};
        }
    }
}
