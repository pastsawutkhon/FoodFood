using System;
using System.Collections;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FoodFood.LocalAI;
using static FoodFood.App.FoodUI;

namespace FoodFood.App
{
    [RequireComponent(typeof(LocalAIService))]
    public sealed partial class FoodFoodApp : MonoBehaviour
    {
        private FoodUI ui;
        private Font font;
        private RectTransform stage, page;
        private CancellationTokenSource pageLife;
        private int version;
        private void Start()
        {
            font=Font.CreateDynamicFontFromOSFont(new[]{"Leelawadee UI","Tahoma","Noto Sans Thai"},32);
            ui=new FoodUI(font);
            stage=new GameObject("Portrait",typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(transform,false);stage.sizeDelta=new Vector2(540,960);stage.localScale=Vector3.one*2;
            ui.Paint(stage,Paper);
            LoadProfile();
            Home();
        }
        private void OnDestroy()
        {
            pageLife?.Cancel();pageLife?.Dispose();StopCamera();ui?.Dispose();
            if(font) Destroy(font);
            foreach(var texture in photos.Values) if(texture) Destroy(texture);
        }
        private void Begin(string name, Action back=null)
        {
            version++;pageLife?.Cancel();pageLife?.Dispose();pageLife=new CancellationTokenSource();StopCamera();
            if(page){page.gameObject.SetActive(false);Destroy(page.gameObject);}
            page=ui.Box(stage,name,0,0,540,960);
            var fade=page.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(Fade(fade));
            if(back!=null) ui.Action(page,"‹  ย้อนกลับ",24,18,140,44,Soft,()=>back());
        }
        private IEnumerator Fade(CanvasGroup group)
        {
            for(float t=0;t<.14f;t+=Time.unscaledDeltaTime)
            { if(!group) yield break;group.alpha=.6f+.4f*t/.14f;yield return null; }
            if(group)group.alpha=1;
        }
        private Text Title(string title,string sub)
        {
            var t=ui.Label(page,"Title",title,28,81,482,58,39,Ink,true);
            ui.Label(page,"Subtitle",sub,30,141,480,66,22,Gray);return t;
        }
        public void Home()
        {
            Begin("FoodFood Home");
            var hero=ui.Art(page,"hero",0,0,540,214);
            var brand=ui.Box(hero.transform,"Brand",24,61,280,65).gameObject.AddComponent<TextMeshProUGUI>();
            brand.text="FoodFood";brand.fontSize=52;brand.fontStyle=FontStyles.Bold;brand.color=Color.white;brand.raycastTarget=false;
            ui.Label(hero.transform,"Tagline","เลือกกินอย่างเข้าใจ",28,131,270,50,25,Color.white);
            ui.Label(page,"Title","วันนี้อยากทำอะไร?",26,248,490,68,37,Ink,true);
            ModeCard("FoodCompare","เปรียบเทียบอาหารและรับคำแนะนำ","drink",332,Mint,()=>SearchPage());
            ModeCard("FoodShopping","ฝึกเลือกอาหารผ่านเกมสนุก ๆ","bread",606,Coral,GameMenu);
        }
        private void ModeCard(string name,string copy,string icon,int y,Color color,UnityEngine.Events.UnityAction open)
        {
            var b = ui.Action(page, name, 24, y, 492, 248, color, open, true).transform;
            var iconFrame = ui.Panel(b, "Illustration", 20, 24, 112, 112, new Color(1, 1, 1, .48f));
            ui.Art(iconFrame, icon, 5, 5, 102, 102);
            ui.Label(b, "Mode", name, 148, 26, 320, 56, 34, Ink, true);
            ui.Label(b, "Description", copy, 148, 81, 322, 64, 22, Ink);
            var action = ui.Panel(b, "Action", 20, 166, 452, 60, new Color(1, 1, 1, .54f));
            ui.Label(action, "Action label", name == "FoodCompare" ? "เปิดเครื่องมือเปรียบเทียบ" : "เลือกภารกิจ",
                16, 0, 360, 60, 21, Forest, true);
            ui.Label(action, "Arrow", "›", 396, 0, 40, 60, 32, Forest, true, TextAnchor.MiddleCenter);
        }
    }
}
