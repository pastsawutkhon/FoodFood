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
        private string shelfGroup;
        private bool swapping;
        private ShopFood swapFrom;
        private Text[] ruleLabels;
        private Text shelfCount;
        private Button swapButton;
        private RectTransform overlay;
        private readonly HashSet<string> discovered = new();
        private bool collectionLoaded;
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
            Begin("FoodShopping Menu",Home);Title("FoodShopping","เลือกระดับแล้วออกไปลุ้นตลาด จัดตะกร้าให้ตรงโจทย์เพื่อสะสมดาว");
            var banner=ui.Panel(page,"Game intro",24,218,492,154,Ink);
            ui.Art(banner,"home-cards",10,15,139,123);
            ui.Label(banner,"Record",$"เล่นแล้ว {PlayerPrefs.GetInt(ProgressKey+"missions")} ภารกิจ\nสะสม {PlayerPrefs.GetInt(ProgressKey+"stars")} ดาว",165,18,290,114,27,Gold,true);
            ui.DisplayLabel(page,"Difficulty","เลือกระดับความท้าทาย",28,392,480,52,28,Ink,true);
            for(int i=0;i<Mission.Levels.Length;i++){
                int d=i;
                var card=ui.Action(page,"ระดับ"+Mission.Levels[i],24,450+i*83,492,72,level==i?Mint:Color.white,()=>{level=d;GameMenu();},true).transform;
                ui.DisplayLabel(card,"Level",Mission.Levels[i],16,2,174,66,25,Ink,true);
                ui.Label(card,"Best",$"สถิติสูงสุด {PlayerPrefs.GetInt(ProgressKey+"best"+i)} ดาว",160,2,314,66,20,Gray,false,TextAnchor.MiddleRight);
            }
            ui.Action(page,"เริ่มภารกิจ",24,725,492,73,Forest,NewMission);
            ui.Action(page,"สมุดสะสมอาหาร",24,829,241,60,Gold,()=>Album());
            ui.Action(page,"วิธีเล่น",275,829,241,60,Soft,Tutorial);
        }
        private void Tutorial()
        {
            Begin("วิธีเล่น",GameMenu);Title("วิธีเล่น","เลือกระดับ เกมจะสุ่มตลาดและโจทย์ให้ตอนเริ่มภารกิจ");
            string[] tips={"ดูงบ จำนวนชิ้น และหมวดที่โจทย์กำหนด","แตะการ์ดเพื่อใส่ตะกร้าและพลิกดูฉลาก แตะซ้ำเพื่อเอาออก","แตะเทียบก่อนสลับ เลือกใบเดิมแล้วแตะใบใหม่เพื่อดูผลต่าง","ส่งได้เมื่อมีของในตะกร้า ตัวเลขสีแดงแสดงข้อที่พลาด ผ่านครบได้สามดาว","ได้อย่างน้อยหนึ่งดาวเพื่อสะสมการ์ด เปิดใบเสร็จเพื่อดูใบใหม่"};
            for(int i=0;i<tips.Length;i++){
                var row=ui.Panel(page,"Step",24,218+i*105,492,89,i%2==0?Mint:Color.white);
                ui.DisplayLabel(row,"Number",(i+1).ToString(),15,5,42,78,27,Forest,true);
                ui.Label(row,"Instruction",tips[i],67,5,411,78,22,Ink);
            }
            ui.Action(page,"เลือกภารกิจ",24,790,492,62,Forest,GameMenu);
        }
        private void NewMission()
        {
            catalog??=MissionGenerator.LoadCatalog();
            int seed=Guid.NewGuid().GetHashCode();
            if(seed==lastSeed)seed++;
            lastSeed=seed;
            mission=MissionGenerator.Generate(catalog,level,seed);
            Retry();
        }
        private void Retry(){
            basket.Clear();swapping=false;swapFrom=null;shelfGroup=null;MissionPage();
        }
        private void MissionPage()
        {
            Begin("ภารกิจ",GameMenu);
            MarketHeader(Mission.Levels[level]+" · ข้อมูลจำลอง");
            ruleLabels=new Text[mission.Rules.Length];
            int boardHeight=8+30*((mission.Rules.Length+1)/2);
            var board=ui.Panel(page,"Objectives",24,211,492,boardHeight,MarketTint);
            for(int i=0;i<ruleLabels.Length;i++) {
                ruleLabels[i]=ui.Label(board,"Rule","",9+i%2*243,3+i/2*30,235,29,17,Forest,true);
                ruleLabels[i].supportRichText=true;
            }
            int filterY=219+boardHeight;
            ui.Action(page,shelfGroup??"ทุกหมวด  ▾",24,filterY,195,41,Soft,ShowFilter);
            shelfCount=ui.Label(page,"Shelf count","",227,filterY,288,41,18,Gray,false,TextAnchor.MiddleRight);
            var visible=mission.Options.Where(f=>shelfGroup==null || f.group==shelfGroup).ToArray();
            int gridTop=filterY+49;
            var grid=ui.Scroll(page,gridTop,738-gridTop,((visible.Length+1)/2)*208+8);
            var layout=grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize=new Vector2(241,196);layout.spacing=new Vector2(10,12);
            layout.padding=new RectOffset(24,24,0,8);layout.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount=2;
            foreach(var option in visible) AddFoodCard(grid,option);
            var footer=ui.Panel(page,"Basket",16,751,508,192,MarketInk);
            budgetInfo=ui.Label(footer,"Budget","",16,1,476,39,22,Gold,true);
            basketInfo=ui.Label(footer,"Summary","",16,40,476,66,19,Color.white);
            var track = ui.Panel(footer, "Basket progress", 16, 107, 476, 7, Hex("#447C67"));
            basketFill = ui.Panel(track, "Fill", 0, 0, 0, 7, Gold);
            swapButton=ui.Action(footer,swapping?"ยกเลิกการเทียบ":"เทียบก่อนสลับ",14,125,232,54,Mint,ToggleSwap);
            submit=ui.Action(footer,"ส่งตะกร้า",254,125,239,54,Gold,FinishMission);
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
            ui.DisplayLabel(front, "Name", item.name, 8, 104, 225, 44, 24, Ink, true, TextAnchor.MiddleCenter);
            ui.Label(front, "Price", item.price + " บาท", 8, 148, 225, 40, 23, Forest, true, TextAnchor.MiddleCenter);
            var p = ui.Panel(face, "Back", 0, 0, 241, 196, Mint);
            bool inBasket=basket.Contains(item);
            front.gameObject.SetActive(!inBasket);
            p.gameObject.SetActive(inBasket);
            float turn = inBasket ? 1f : 0f;
            Coroutine animation = null;
            button.onClick.AddListener(() =>
            {
                if(swapping){PickSwap(item);return;}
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
            ui.DisplayLabel(p,"Name",item.name,12,54,217,32,22,Ink,true);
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
            submit.interactable=basket.Count>0;
            swapButton.interactable=basket.Count>0 && basket.Count<mission.Options.Length;
            shelfCount.text=swapping ? (swapFrom==null?"เลือกใบในตะกร้าที่จะเปลี่ยน":"เลือกใบใหม่บนชั้น") : $"{mission.Options.Count(f=>shelfGroup==null || f.group==shelfGroup)} ใบบนชั้น";
            for(int i=0;i<mission.Rules.Length;i++){
                var rule=mission.Rules[i];
                int value=rule.Value(basket,t);
                bool warn=value>rule.Max || (basket.Count>=mission.Count && value<rule.Min);
                string actual=warn?$"<color=#A32828>{value}</color>":value.ToString();
                ruleLabels[i].text=$"{rule.Label}  {actual} / {rule.Target}";
            }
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
            LoadCollection();
            var fresh=stars>=1 ? mission.Options.Where(f=>basket.Contains(f) && discovered.Add(f.id)).ToArray() : Array.Empty<ShopFood>();
            if(fresh.Length>0) PlayerPrefs.SetString(ProgressKey+"collection",string.Join(",",discovered.OrderBy(id=>id)));
            PlayerPrefs.Save();
            Begin("ผลภารกิจ",GameMenu);
            MarketHeader($"ระดับ{Mission.Levels[level]} · ผ่าน {passed}/{mission.Rules.Length} เงื่อนไข");
            var award=ui.Panel(page,"Award",24,214,492,117,stars==3?Gold:MarketTint);
            if (stars == 3) StartCoroutine(Celebrate(award));
            var starLabel=ui.Label(award,"Stars","",0,0,492,117,53,Forest,true,TextAnchor.MiddleCenter);
            StartCoroutine(Reveal(starLabel,stars));
            var totals=Mission.Totals(basket);
            var ordered=mission.Rules.OrderBy(rule=>rule.Pass(rule.Value(basket,totals))).ToArray();
            for(int i=0;i<ordered.Length;i++)
            {
                var r=ordered[i]; int actual=r.Value(basket,totals);bool pass=r.Pass(actual);
                var row=ui.Panel(page,"Condition",24,342+i*39,492,37,pass?Soft:Coral);
                ui.Label(row,"Evaluation",$"{(pass?"ผ่าน":"ลองอีกครั้ง")}   {r.Label}   {actual}   (เป้า {r.Target})",12,0,468,37,19,Ink);
            }
            ui.Label(page,"Totals",$"{totals[0]} บาท  •  {totals[4]} kcal  •  โปรตีน {totals[2]} ก.\nน้ำตาล {totals[1]} ก.  ไขมัน {totals[5]} ก.  โซเดียม {totals[3]} มก.",26,620,486,59,19,Gray);
            string feedback=stars==3
                ? $"ผ่านครบทุกข้อ · {BudgetText(mission.Rules[0].Max-totals[0])}\nลองหาตะกร้าอีกแบบที่ได้สามดาว"
                : MissedTarget(ordered[0],ordered[0].Value(basket,totals))+"\nลองสลับสินค้าแล้วจัดตะกร้าใหม่";
            ui.Label(page,"Feedback",feedback,26,684,488,63,21,Forest,true);
            ui.Action(page,fresh.Length>0?$"ใบเสร็จ · ได้การ์ดใหม่ {fresh.Length} ใบ":"ดูใบเสร็จ",24,759,492,52,Soft,()=>Receipt(fresh,stars));
            var retry=ui.Action(page,"ลองภารกิจเดิม",24,829,238,64,Mint,Retry);
            retry.GetComponentInChildren<Text>().text=stars==3 ? "ลองตะกร้าอีกแบบ" : "ลองจัดใหม่";
            ui.Action(page,"ภารกิจใหม่",275,829,241,64,Forest,NewMission);
        }
        private static string MissedTarget(Rule rule,int actual)
        {
            if (rule.Metric==Metric.Pieces) return $"จำนวนสินค้า {actual} ชิ้น · เป้าหมาย {rule.Min} ชิ้น";
            if (rule.Metric==Metric.Group) return "ยังขาด"+rule.Group;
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
