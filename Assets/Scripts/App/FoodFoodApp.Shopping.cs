using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using FoodFood.Shopping;
using static FoodFood.App.FoodUI;

namespace FoodFood.App
{
    public sealed partial class FoodFoodApp
    {
        private ShopFood[] catalog;
        private Mission mission;
        private readonly HashSet<ShopFood> basket=new();
        private int level, lastSeed;
        private Text basketInfo;
        private Text budgetInfo;
        private Coroutine budgetFlash;
        private Button submit;
        private RectTransform basketFill;
        private Coroutine filling;
        private static string Icon(string category) => category switch {
            "นม" or "ถั่ว" or "น้ำ" or "เครื่องดื่ม" or "น้ำผลไม้" => "drink",
            "ขนมปัง" or "แซนด์วิช" or "ขนม" => "bread", "ผลไม้" or "ผัก" => "fruit", _ => "bowl" };
        private const string ProgressKey="FoodFood.Progress.";
        private void GameMenu()
        {
            Begin("FoodShopping Menu",Home);Title("FoodShopping","เลือกอาหารให้ครบตามโจทย์ แล้วสะสมดาวจากตะกร้าของคุณ");
            var banner=ui.Panel(page,"Game intro",24,218,492,154,Ink);
            ui.Art(banner,"home-cards",10,15,139,123);
            ui.Label(banner,"Record",$"เล่นแล้ว {PlayerPrefs.GetInt(ProgressKey+"missions")} ภารกิจ\nสะสม {PlayerPrefs.GetInt(ProgressKey+"stars")} ดาว",165,18,290,114,27,Gold,true);
            ui.Label(page,"Difficulty","เลือกระดับความท้าทาย",28,394,460,58,29,Ink,true);
            for(int i=0;i<3;i++)
            {
                int d=i;int y=470+i*90;
                var card=ui.Action(page,"ระดับ"+Mission.Levels[i],24,y,492,76,i==level?Hex("#DAF581"):Color.white,()=>{level=d;Chime(1f+d*.12f);GameMenu();},true).transform;
                ui.DisplayLabel(card,"Level",Mission.Levels[i],16,2,180,70,24,Ink,true);
                ui.Label(card,"Best","สถิติสูงสุด "+PlayerPrefs.GetInt(ProgressKey+"best"+i)+" ดาว",204,2,265,70,20,Gray,false,TextAnchor.MiddleRight);
            }
            ui.Action(page,"เริ่มภารกิจ",24,759,492,65,Forest,NewMission);
            ui.Action(page,"วิธีเล่น",24,841,492,56,Soft,Tutorial);
        }
        private void Tutorial()
        {
            Begin("วิธีเล่น",GameMenu);Title("วิธีเล่น","ทุกภารกิจมีตะกร้าที่ผ่านได้มากกว่าหนึ่งแบบ");
            string[] tips={"อ่านงบ จำนวนชิ้น และเงื่อนไขของภารกิจ","ดูชื่อสินค้าและราคาที่หน้าการ์ด","แตะเพื่อใส่ตะกร้าและพลิกดูฉลาก แตะซ้ำเพื่อเอาออก","ดูยอดรวมและงบคงเหลือด้านล่าง","ส่งตะกร้าเมื่อครบจำนวน ผ่านทุกข้อได้สามดาว"};
            for(int i=0;i<tips.Length;i++)
            {
                var p=ui.Panel(page,"Step",24,221+i*105,492,91,i%2==0?Mint:Color.white);
                ui.Label(p,"Step number",(i+1).ToString(),18,0,42,91,34,Forest,true);
                ui.DisplayLabel(p,"Instruction",tips[i],74,4,396,80,22,Ink);
            }
            ui.Action(page,"เลือกภารกิจ",24,790,492,62,Forest,GameMenu);
        }
        private void NewMission()
        {
            catalog??=MissionGenerator.LoadCatalog();
            int seed=Guid.NewGuid().GetHashCode();
            if(seed==lastSeed)seed++;
            lastSeed=seed;mission=MissionGenerator.Generate(catalog,level,seed);
            Retry();
        }
        private void Retry(){basket.Clear();MissionPage();}
        private void MissionPage()
        {
            Begin("ภารกิจ",GameMenu);
            ui.Label(page,"Difficulty",Mission.Levels[level]+"  •  สินค้าและราคาจำลอง",182,13,330,44,18,Mint,false,TextAnchor.MiddleRight);
            ui.DisplayLabel(page,"Mission",Mission.Titles[mission.Type],24,76,492,58,35,Ink,true);
            ui.DisplayLabel(page,"Count",$"เลือก {mission.Count} ชิ้น  ·  แตะการ์ดเพื่อใส่ตะกร้าและดูฉลาก",26,134,490,42,22,Gray);
            int boardHeight = 16 + 38 * ((mission.Rules.Length + 1) / 2);
            var board=ui.Panel(page,"Objectives",24,187,492,boardHeight,Mint);
            for(int i=0;i<mission.Rules.Length;i++)
            {
                var r=mission.Rules[i];ui.Label(board,"Rule",Mission.Labels[(int)r.Metric]+" "+r.Target,12+(i%2)*236,4+(i/2)*38,233,37,18,Forest,true);
            }
            int rows=(mission.Options.Length+1)/2;
            int gridTop = 201 + boardHeight;
            var grid=ui.Scroll(page,gridTop,738-gridTop,rows*208+8);
            var layout=grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize=new Vector2(241,196);layout.spacing=new Vector2(10,12);
            layout.padding=new RectOffset(24,24,0,8);layout.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount=2;
            foreach(var option in mission.Options) AddFoodCard(grid,option);
            var footer=ui.Panel(page,"Basket",16,751,508,192,Forest);
            budgetInfo=ui.Label(footer,"Budget","",16,1,476,39,22,Gold,true);
            basketInfo=ui.Label(footer,"Summary","",16,40,476,66,19,Color.white);
            var track = ui.Panel(footer, "Basket progress", 16, 107, 476, 7, Hex("#447C67"));
            basketFill = ui.Panel(track, "Fill", 0, 0, 0, 7, Gold);
            submit=ui.Action(footer,"ส่งตะกร้า",14,125,480,54,Gold,FinishMission);
            UpdateBasket();
        }
        private void AddFoodCard(RectTransform grid,ShopFood item)
        {
            var slot = ui.Box(grid, item.name, 0, 0, 241, 196);
            var hit = slot.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            var face = ui.Box(slot, "Flip", 0, 0, 241, 196);
            face.pivot = new Vector2(.5f, .5f);
            face.anchoredPosition = new Vector2(120.5f, -98);
            var front = ui.Panel(face, "Front", 0, 0, 241, 196, Color.white);
            string icon = Icon(item.category);
            string productArt = "Products/" + item.id;
            if (!Resources.Load<Texture2D>("FoodArt/" + productArt)) productArt = icon;
            Color tint = icon switch {
                "drink" => Hex("#D9EFEA"), "bread" => Hex("#FBE3BB"),
                "fruit" => Hex("#FCDBCF"), _ => Hex("#E7EDCE")
            };
            var showcase = ui.Panel(front, "Illustration", 7, 7, 227, 96, tint);
            ui.Art(showcase, productArt, 69, 2, 90, 90);
            ui.Label(showcase, "Add", "+", 188, 2, 33, 34, 26, Forest, true, TextAnchor.MiddleCenter);
            ui.Label(front, "Name", item.name, 8, 104, 225, 44, 24, Ink, true, TextAnchor.MiddleCenter);
            ui.Label(front, "Price", item.price + " บาท", 8, 148, 225, 40, 23, Forest, true, TextAnchor.MiddleCenter);
            var p = ui.Panel(face, "Back", 0, 0, 241, 196, Mint);
            p.gameObject.SetActive(false);
            float turn = 0f;
            Coroutine animation = null;
            button.onClick.AddListener(() =>
            {
                bool selected = basket.Add(item);
                if (!selected) basket.Remove(item);
                Chime(selected ? 1.05f + .07f*basket.Count : .8f);
                UpdateBasket(true);
                if (animation != null) StopCoroutine(animation);
                animation = StartCoroutine(FlipCard(selected));
            });
            IEnumerator FlipCard(bool selected)
            {
                float target = selected ? 1f : 0f;
                while (face && turn != target)
                {
                    turn = Mathf.MoveTowards(turn, target, Time.unscaledDeltaTime / .27f);
                    float angle = Mathf.PI * turn;
                    face.localScale = new Vector3(Mathf.Max(.025f, Mathf.Abs(Mathf.Cos(angle))), 1f + .055f * Mathf.Sin(angle), 1);
                    front.gameObject.SetActive(turn < .5f);
                    p.gameObject.SetActive(turn >= .5f);
                    yield return null;
                }
                animation = null;
            }
            ui.Art(p,productArt,5,2,54,54);
            ui.Label(p,"Price",item.price+" บาท",64,4,116,50,23,Forest,true);
            ui.Label(p,"Selected","✓",185,4,48,48,26,Forest,true,TextAnchor.MiddleCenter);
            ui.Label(p,"Name",item.name,12,54,217,32,22,Ink,true);
            ui.Label(p,"Unit",$"{item.quantity} {(item.unit=="g"?"กรัม":"มล.")}  ·  {item.kcal} kcal",12,88,216,31,18,Gray);
            AddCardMetric(p, "น้ำตาล", item.sugar, "ก.", 12, 124, 100);
            AddCardMetric(p, "ไขมัน", item.fat, "ก.", 114, 124, 119);
            AddCardMetric(p, "โปรตีน", item.protein, "ก.", 12, 154, 100);
            AddCardMetric(p, "โซเดียม", item.sodium, "มก.", 114, 154, 119);
        }
        private void AddCardMetric(Transform parent, string name, int value, string unit, int x, int y, int width)
        {
            ui.Label(parent, name, $"{name} {value} {unit}", x, y, width, 30, 18, Ink);
        }

        private IEnumerator Pulse(RectTransform target)
        {
            for(float t=0;t<.18f;t+=Time.unscaledDeltaTime)
            {
                if(!target)yield break;
                target.localScale=Vector3.one*(1+.20f*Mathf.Sin(t/.18f*Mathf.PI));yield return null;
            }
            if(target)target.localScale=Vector3.one;
        }
        private static string BudgetText(int remaining) => remaining < 0
            ? $"เกินงบ {-remaining} บาท" : remaining == 0 ? "ใช้งบพอดี" : $"เหลืองบ {remaining} บาท";

        private IEnumerator HighlightBudget(Text label, Color restingColor)
        {
            for (float t=0; t<1 && label; t+=Time.unscaledDeltaTime/.38f)
            {
                label.color=Color.Lerp(Color.white,restingColor,t);
                yield return null;
            }
            if (label) label.color=restingColor;
        }
        private void UpdateBasket(bool changed=false)
        {
            var t=Mission.Totals(basket);
            int remaining=mission.Rules[0].Max-t[0];
            budgetInfo.text=$"{BudgetText(remaining)}   ·   ใช้ {t[0]} บาท";
            Color budgetColor=remaining<0 ? Coral : Gold;
            if (budgetFlash!=null) StopCoroutine(budgetFlash);
            budgetInfo.color=budgetColor;
            if (changed) budgetFlash=StartCoroutine(HighlightBudget(budgetInfo,budgetColor));
            basketInfo.text=$"ตะกร้า {basket.Count}/{mission.Count} ชิ้น   ·   {t[4]} kcal   โปรตีน {t[2]} ก.\nน้ำตาล {t[1]} ก.   ไขมัน {t[5]} ก.   โซเดียม {t[3]} มก.";
            submit.interactable=basket.Count==mission.Count;
            if (filling != null) StopCoroutine(filling);
            filling = StartCoroutine(EaseWidth(basketFill,476f*Mathf.Clamp01((float)basket.Count/mission.Count),.18f));
            basketFill.GetComponent<Image>().color = basket.Count > mission.Count ? Coral : Gold;
        }
        private void FinishMission()
        {
            int stars=mission.Grade(basket,out int passed);
            if(stars<0 || !submit.interactable)return;
            submit.interactable=false;
            PlayerPrefs.SetInt(ProgressKey+"missions",PlayerPrefs.GetInt(ProgressKey+"missions")+1);
            PlayerPrefs.SetInt(ProgressKey+"stars",PlayerPrefs.GetInt(ProgressKey+"stars")+stars);
            PlayerPrefs.SetInt(ProgressKey+"best"+level,Math.Max(stars,PlayerPrefs.GetInt(ProgressKey+"best"+level)));
            PlayerPrefs.Save();
            Begin("ผลภารกิจ",GameMenu);
            Title(Mission.Titles[mission.Type],$"ระดับ{Mission.Levels[level]}  •  ผ่าน {passed}/{mission.Rules.Length} เงื่อนไข ({100f*passed/mission.Rules.Length:0.#}%)");
            var award=ui.Panel(page,"Award",24,213,492,127,stars==3?Gold:Mint);
            if (stars == 3) StartCoroutine(Celebrate(award));
            var starLabel=ui.Label(award,"Stars","",0,0,492,126,53,Forest,true,TextAnchor.MiddleCenter);
            StartCoroutine(Reveal(starLabel,stars));
            var totals=Mission.Totals(basket);
            var ordered=mission.Rules.OrderBy(rule=>rule.Pass(totals[(int)rule.Metric])).ToArray();
            for(int i=0;i<ordered.Length;i++)
            {
                var r=ordered[i]; int actual=totals[(int)r.Metric];bool pass=r.Pass(actual);
                var row=ui.Panel(page,"Condition",24,355+i*48,492,44,pass?Soft:Coral);
                ui.Label(row,"Evaluation",$"{(pass?"ผ่าน":"ลองอีกครั้ง")}   {Mission.Labels[(int)r.Metric]}   {actual}   (เป้า {r.Target})",12,0,468,44,20,Ink);
            }
            ui.Label(page,"Totals",$"{totals[0]} บาท  •  {totals[4]} kcal  •  โปรตีน {totals[2]} ก.\nน้ำตาล {totals[1]} ก.  ไขมัน {totals[5]} ก.  โซเดียม {totals[3]} มก.",26,652,486,73,20,Gray);
            string feedback=stars==3
                ? $"ผ่านครบทุกข้อ · {BudgetText(mission.Rules[0].Max-totals[0])}\nลองหาตะกร้าอีกแบบที่ได้สามดาว"
                : MissedTarget(ordered[0],totals[(int)ordered[0].Metric])+"\nลองสลับสินค้าแล้วจัดตะกร้าใหม่";
            ui.Label(page,"Feedback",feedback,26,730,488,76,23,Forest,true);
            var retry=ui.Action(page,"ลองภารกิจเดิม",24,829,238,64,Mint,Retry);
            retry.GetComponentInChildren<Text>().text=stars==3 ? "ลองตะกร้าอีกแบบ" : "ลองจัดใหม่";
            ui.Action(page,"ภารกิจใหม่",275,829,241,64,Forest,NewMission);
        }
        private static string MissedTarget(Rule rule,int actual)
        {
            if (rule.Metric==Metric.Cost) return BudgetText(rule.Max-actual);
            string[] names={"ราคา","น้ำตาล","โปรตีน","โซเดียม","พลังงาน","ไขมัน","หมวดอาหาร"};
            string[] units={"บาท","กรัม","กรัม","มก.","kcal","กรัม","หมวด"};
            int i=(int)rule.Metric;
            return actual<rule.Min ? $"ขาด{names[i]}อีก {rule.Min-actual} {units[i]}"
                : $"{names[i]}เกินเป้า {actual-rule.Max} {units[i]}";
        }
        private IEnumerator Reveal(Text text,int earned)
        {
            for(int i=0;i<=earned;i++){if(!text)yield break;if(i>0)Chime(1f+i*.19f);text.text=new string('★',i)+new string('☆',3-i);yield return Pulse(text.rectTransform);}
        }
        private IEnumerator Celebrate(RectTransform award)
        {
            const int count = 14;
            var pieces = new RectTransform[count];
            for (int i = 0; i < count; i++)
                pieces[i] = ui.Panel(award, "Confetti", 0, 0, 6 + i % 4, 8, i % 2 == 0 ? Forest : Color.white);
            for (float t = 0; t < 1f && award; t += Time.unscaledDeltaTime / .8f)
            {
                for (int i = 0; i < count; i++)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    float x = 246 + side * (86 + (46 + i * 4) * t);
                    float y = 83 - (155 + (i % 5) * 25) * t + 210 * t * t;
                    pieces[i].anchoredPosition = new Vector2(x, -y);
                    pieces[i].localRotation = Quaternion.Euler(0, 0, side * (22 * i + 240 * t));
                    pieces[i].localScale = Vector3.one * (1 - t * t);
                }
                yield return null;
            }
            if (award) foreach (var piece in pieces) Destroy(piece.gameObject);
        }
    }
}
