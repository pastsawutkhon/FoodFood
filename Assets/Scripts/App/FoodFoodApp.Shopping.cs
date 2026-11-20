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
        private Button submit;
        private static string Icon(string category) => category switch {
            "นม" or "ถั่ว" or "น้ำ" or "เครื่องดื่ม" or "น้ำผลไม้" => "drink",
            "ขนมปัง" or "แซนด์วิช" or "ขนม" => "bread", "ผลไม้" or "ผัก" => "fruit", _ => "bowl" };
        private const string ProgressKey="FoodFood.Progress.";
        private void GameMenu()
        {
            Begin("FoodShopping Menu",Home);Title("FoodShopping","เลือกอาหารให้ครบตามโจทย์ แล้วสะสมดาวจากตะกร้าของคุณ");
            var banner=ui.Panel(page,"Game intro",24,218,492,154,Coral);
            ui.Art(banner,"bread",12,8,130,130);
            ui.Label(banner,"Record",$"เล่นแล้ว {PlayerPrefs.GetInt(ProgressKey+"missions")} ภารกิจ\nสะสม {PlayerPrefs.GetInt(ProgressKey+"stars")} ดาว",165,18,290,114,27,Ink,true);
            ui.Label(page,"Difficulty","เลือกระดับความท้าทาย",28,394,460,58,29,Ink,true);
            for(int i=0;i<3;i++)
            {
                int d=i;int y=470+i*90;
                var card=ui.Action(page,"ระดับ"+Mission.Levels[i],24,y,492,76,i==level?Mint:Color.white,()=>{level=d;GameMenu();},true).transform;
                ui.Label(card,"Level",Mission.Levels[i],16,2,180,70,24,Ink,true);
                ui.Label(card,"Best","สถิติสูงสุด "+PlayerPrefs.GetInt(ProgressKey+"best"+i)+" ดาว",204,2,265,70,20,Gray,false,TextAnchor.MiddleRight);
            }
            ui.Action(page,"เริ่มภารกิจ",24,759,492,65,Forest,NewMission);
            ui.Action(page,"วิธีเล่น",24,841,492,56,Soft,Tutorial);
        }
        private void Tutorial()
        {
            Begin("วิธีเล่น",GameMenu);Title("วิธีเล่น","ทุกภารกิจมีตะกร้าที่ผ่านได้มากกว่าหนึ่งแบบ");
            string[] tips={"อ่านงบ จำนวนชิ้น และเงื่อนไขของภารกิจ","ดูราคาและสารอาหารต่อชิ้นบนการ์ด","แตะการ์ดเพื่อเพิ่ม แตะอีกครั้งเพื่อเอาออก","ดูยอดรวมและงบคงเหลือด้านล่าง","ส่งตะกร้าเมื่อครบจำนวน ผ่านทุกข้อได้สามดาว"};
            for(int i=0;i<tips.Length;i++)
            {
                var p=ui.Panel(page,"Step",24,221+i*105,492,91,i%2==0?Mint:Color.white);
                ui.Label(p,"Step number",(i+1).ToString(),18,0,42,91,34,Forest,true);
                ui.Label(p,"Instruction",tips[i],74,4,396,80,22,Ink);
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
            ui.Label(page,"Difficulty",Mission.Levels[level]+"  •  สินค้าและราคาจำลอง",182,18,330,44,18,Gray,false,TextAnchor.MiddleRight);
            ui.Label(page,"Mission",Mission.Titles[mission.Type],24,76,492,58,35,Ink,true);
            ui.Label(page,"Count",$"เลือก {mission.Count} จาก {mission.Options.Length} ชิ้น ให้ครบตามเงื่อนไข",26,134,490,42,22,Gray);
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
            basketInfo=ui.Label(footer,"Summary","",16,5,478,115,20,Color.white);
            submit=ui.Action(footer,"ส่งตะกร้า",14,125,480,54,Gold,FinishMission);
            UpdateBasket();
        }
        private void AddFoodCard(RectTransform grid,ShopFood item)
        {
            Button button=null; Text mark=null;
            button=ui.Action(grid,item.name,0,0,241,196,Color.white,()=>
            {
                if(!basket.Remove(item))basket.Add(item);
                bool selected=basket.Contains(item);
                button.image.color=selected?Mint:Color.white;
                mark.text=selected?"✓":"＋";
                StartCoroutine(Pulse(mark.rectTransform));
                UpdateBasket();
            },true);
            var p=button.transform;
            ui.Art(p,Icon(item.category),5,2,54,54);
            ui.Label(p,"Price",item.price+" บาท",64,4,116,50,23,Forest,true);
            mark=ui.Label(p,"Selected","＋",185,4,48,48,26,Forest,true,TextAnchor.MiddleCenter);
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
        private void UpdateBasket()
        {
            var t=Mission.Totals(basket);
            basketInfo.text=$"ตะกร้า {basket.Count}/{mission.Count} ชิ้น   •   {t[0]} บาท   •   คงเหลือ {mission.Rules[0].Max-t[0]} บาท\n{t[4]} kcal   น้ำตาล {t[1]} ก.   โปรตีน {t[2]} ก.\nไขมัน {t[5]} ก.   โซเดียม {t[3]} มก.";
            submit.interactable=basket.Count==mission.Count;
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
            var starLabel=ui.Label(award,"Stars","",0,0,492,126,53,Forest,true,TextAnchor.MiddleCenter);
            StartCoroutine(Reveal(starLabel,stars));
            var totals=Mission.Totals(basket);
            for(int i=0;i<mission.Rules.Length;i++)
            {
                var r=mission.Rules[i]; int actual=totals[(int)r.Metric];bool pass=r.Pass(actual);
                var row=ui.Panel(page,"Condition",24,355+i*48,492,44,pass?Soft:Coral);
                ui.Label(row,"Evaluation",$"{(pass?"ผ่าน":"ลองอีกครั้ง")}   {Mission.Labels[(int)r.Metric]}   {actual}   (เป้า {r.Target})",12,0,468,44,20,Ink);
            }
            ui.Label(page,"Totals",$"{totals[0]} บาท  •  {totals[4]} kcal  •  โปรตีน {totals[2]} ก.\nน้ำตาล {totals[1]} ก.  ไขมัน {totals[5]} ก.  โซเดียม {totals[3]} มก.",26,652,486,73,20,Gray);
            ui.Label(page,"Feedback",stars==3?"ครบทุกเป้าหมาย! ลองหาตะกร้าอีกแบบที่ผ่านได้เช่นกัน":totals[0]>mission.Rules[0].Max?"งบเกินจึงได้สูงสุดหนึ่งดาว ลองสลับสินค้าราคาต่ำลง":"ลองสลับสินค้าหนึ่งชิ้น แล้วดูว่าเงื่อนไขที่ยังขาดดีขึ้นหรือไม่",26,730,488,68,21,Forest,true);
            ui.Action(page,"ลองภารกิจเดิม",24,829,238,64,Mint,Retry);
            ui.Action(page,"ภารกิจใหม่",275,829,241,64,Forest,NewMission);
        }
        private IEnumerator Reveal(Text text,int earned)
        {
            for(int i=0;i<=earned;i++){if(!text)yield break;text.text=new string('★',i)+new string('☆',3-i);yield return Pulse(text.rectTransform);}
        }
    }
}
