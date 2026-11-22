using System.Linq;
using FoodFood.Shopping;
using FoodFood.Products;
using NUnit.Framework;
public sealed class FoodFoodJourneyTests
{
    [Test] public void ReproducibleBalancedMissions()
    {
        var catalog = MissionGenerator.LoadCatalog();
        Assert.That(catalog.Select(x => x.id).Distinct().Count(), Is.EqualTo(300));
        foreach(var food in catalog)
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.Texture2D>("FoodArt/Products/"+food.id),food.name);
        var randomMarkets = Enumerable.Range(0,100).Select(seed=>MissionGenerator.Generate(catalog,1,seed).Market);
        CollectionAssert.AreEquivalent(Enumerable.Range(0,MissionGenerator.Markets.Length),randomMarkets.Distinct());
        for (int difficulty = 0; difficulty < 3; difficulty++)
        for (int market = 0; market < 8; market++)
        for (int seed = 0; seed < 14; seed++)
        {
            var m = MissionGenerator.Generate(catalog, difficulty, seed,market);
            var again = MissionGenerator.Generate(catalog, difficulty, seed,market);
            CollectionAssert.AreEqual(m.Options, again.Options);
            CollectionAssert.AreEqual(m.Rules.Select(r => (r.Metric,r.Target)), again.Rules.Select(r => (r.Metric,r.Target)));
            Assert.AreEqual(new[]{10,16,24}[difficulty],m.Options.Distinct().Count());
            Assert.IsTrue(m.Options.All(f=>f.markets.Contains(market)));
            Assert.AreEqual(2,m.Baskets().Where(b=>m.Grade(b,out _)==3).Take(2).Count());
            Assert.IsTrue(m.Baskets().Any(b=>m.Grade(b,out _)<3));
            Assert.That(m.Grade(m.Options.Take(1).ToArray(),out _),Is.InRange(0,2));
            Assert.That(m.Grade(m.Options,out _),Is.InRange(0,1));
            Assert.That(m.Grade(new ShopFood[0], out _), Is.EqualTo(-1));
            if (m.Count > 1) Assert.That(m.Grade(Enumerable.Repeat(m.Options[0],m.Count).ToArray(), out _), Is.EqualTo(-1));
        }
    }

    [TestCase(10,10,true,3)][TestCase(6,10,true,2)][TestCase(3,10,true,1)][TestCase(2,10,true,0)][TestCase(9,10,false,1)]
    public void Stars(int passed,int total,bool budget,int expected) => Assert.AreEqual(expected,Mission.Stars(passed,total,budget));

    [Test] public void ScannerReadsAnEan13Frame()
    {
        const string code = "5449000000996";
        var bars = new ZXing.OneD.EAN13Writer().encode(code,ZXing.BarcodeFormat.EAN_13,420,100);
        var pixels = new UnityEngine.Color32[bars.Width * bars.Height];
        for (int y=0;y<bars.Height;y++)
        for (int x=0;x<bars.Width;x++)
            pixels[y*bars.Width+x] = bars[x,y] ? UnityEngine.Color.black : UnityEngine.Color.white;
        Assert.AreEqual(code,new BarcodeFrameDecoder().Decode(pixels,bars.Width,bars.Height));
    }

    [Test] public void ProfileAndGoal()
    {
        var profile = new HealthProfile { age = 30, height = 200, weight = 80 };
        Assert.AreEqual(20,profile.Bmi);
        profile.age = 19;
        StringAssert.Contains("ต่ำกว่า 20",profile.Context);
        profile.height = 0;
        Assert.IsFalse(profile.Valid);
        var pool = ProductRepository.Shared.GetCuratedPool();
        var soda = pool[1].Product;
        var zero = pool[3].Product;
        var comparison=RecommendationEngine.Compare(soda,zero,1,false);
        Assert.AreEqual(2,comparison.Winner);
        StringAssert.Contains("น้อยกว่า",comparison.Summary);
        StringAssert.Contains(comparison.Basis,comparison.Summary);
        StringAssert.Contains(RecommendationEngine.Units[1],comparison.Summary);
        StringAssert.Contains("เท่ากัน",RecommendationEngine.Compare(soda,soda,1,false).Summary);
        Assert.IsFalse(RecommendationEngine.Compare(soda,pool[0].Product,1,false).Comparable);
    }
}
