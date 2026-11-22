using System;
using System.Linq;
using FoodFood.Shopping;
using UnityEngine;
using UnityEngine.UI;
using static FoodFood.App.FoodUI;

namespace FoodFood.App
{
    public sealed partial class FoodFoodApp
    {
        private static readonly string[] MarketColors={"#FBDCB4","#F8E8AD","#C5E3BD","#B4E5DA","#DAD0F0","#BBD9EB","#F3D2BF","#CEE7B6"};
        private static readonly string[] MarketInks={"#59382C","#624421","#274F43","#164E52","#383054","#27475B","#56382E","#304D33"};
        private Color MarketTint => Hex(MarketColors[mission.Market]);
        private Color MarketInk => Hex(MarketInks[mission.Market]);
        private void MarketHeader(string status)
        {
            ui.Label(page,"Difficulty",status,172,12,344,45,20,Mint,false,TextAnchor.MiddleRight);
            var banner=ui.Panel(page,"Market banner",0,71,540,129,MarketInk);
            var panorama=ui.Art(banner,"MarketPanoramas",0,0,540,129);
            // The atlas is arranged top to bottom. Unity UVs start at the bottom.
            int market=mission.Market;
            const float visibleHeight=.25f*(129f/540f)*3f;
            panorama.uvRect=new Rect((market%2)*.5f,(3-market/2)*.25f+(.25f-visibleHeight)/2,.5f,visibleHeight);
            var shade=MarketInk; shade.a=.91f;
            var plate=ui.Panel(banner,"Market sign",14,25,259,83,shade);
            ui.DisplayLabel(plate,"Market name",MissionGenerator.Markets[market],12,2,237,45,29,Color.white,true);
            ui.Label(plate,"Mission",mission.Title,13,47,236,31,20,MarketTint,true);
        }

        private void CloseOverlay()
        {
            if(!overlay)return;
            overlay.gameObject.SetActive(false);Destroy(overlay.gameObject);overlay=null;
        }
        private RectTransform Sheet(string title,int height)
        {
            CloseOverlay();
            overlay=ui.Box(page,"แผงรายละเอียด",0,0,540,960);
            var dim=overlay.gameObject.AddComponent<Image>();
            dim.color=new Color(0,0,0,.48f);
            var panel=ui.Panel(overlay,"Sheet",16,(960-height)/2,508,height,Paper);
            ui.DisplayLabel(panel,"Heading",title,18,12,387,51,27,Ink,true);
            ui.Action(panel,"ปิด",420,16,68,42,Soft,CloseOverlay);
            return panel;
        }
        private void ShowFilter()
        {
            var groups=new[]{(string)null}.Concat(mission.Options.Select(f=>f.group).Distinct()).ToArray();
            var panel=Sheet("เลือกหมวดบนชั้น",90+((groups.Length+1)/2)*62);
            for(int i=0;i<groups.Length;i++)
            {
                string group=groups[i];
                ui.Action(panel,group??"ทั้งหมด",16+i%2*240,76+i/2*62,230,48,group==shelfGroup?Mint:Soft,
                    ()=>{shelfGroup=group;MissionPage();});
            }
        }
        private void ToggleSwap()
        {
            swapping=!swapping;swapFrom=null;shelfGroup=null;MissionPage();
        }
        private void PickSwap(ShopFood food)
        {
            if(basket.Contains(food))
            {
                swapFrom=food;
                shelfCount.text="แทน "+food.name+" · เลือกใบใหม่";
                Chime(1f);
                return;
            }
            if(swapFrom==null){shelfCount.text="แตะใบที่อยู่ในตะกร้าก่อน";return;}
            var before=Mission.Totals(basket);
            var next=basket.Where(f=>f!=swapFrom).Append(food).ToArray();
            var after=Mission.Totals(next);
            var panel=Sheet("เทียบก่อนสลับ",290+43*mission.Rules.Length);
            ui.Art(panel,"Products/"+swapFrom.id,55,62,81,81);
            ui.Art(panel,"Products/"+food.id,350,62,81,81);
            ui.Label(panel,"Swap",swapFrom.name+"   →   "+food.name,16,145,476,40,22,Ink,true,TextAnchor.MiddleCenter);
            for(int i=0;i<mission.Rules.Length;i++)
            {
                var r=mission.Rules[i];
                int old=r.Value(basket,before), value=r.Value(next,after);
                string delta=(value-old).ToString("+0;-0;0");
                bool pass=r.Pass(value);
                ui.Label(panel,"Delta",$"{r.Label}    {old} → {value}  ({delta})     {(pass?"ผ่าน":"ยังไม่ผ่าน")}",26,190+i*43,460,38,20,pass?Forest:Hex("#A32828"));
            }
            ui.Action(panel,"ยืนยันสลับสินค้า",18,217+43*mission.Rules.Length,472,54,Forest,()=>{
                basket.Remove(swapFrom);basket.Add(food);
                swapping=false;swapFrom=null;Chime(1.25f);MissionPage();
            });
        }
        private void LoadCollection()
        {
            if(collectionLoaded)return;
            collectionLoaded=true;
            discovered.UnionWith(PlayerPrefs.GetString(ProgressKey+"collection","").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries));
        }
        private void Receipt(ShopFood[] fresh,int stars)
        {
            var items=basket.OrderBy(f=>f.name).ToArray();
            var panel=Sheet("ใบเสร็จจากตลาด",700);
            ui.Label(panel,"Venue",MissionGenerator.Markets[mission.Market]+"  ·  "+new string('★',stars)+new string('☆',3-stars),21,69,464,42,23,Forest,true);
            var list=ui.Scroll(panel,120,418,items.Length*62);
            for(int i=0;i<items.Length;i++){
                var f=items[i];
                ui.Art(list,"Products/"+f.id,23,i*62,54,54);
                ui.Label(list,"Item",f.name,85,i*62,228,55,21,Ink,true);
                ui.Label(list,"Stamp",fresh.Contains(f)?"ได้ใบใหม่":"",312,i*62,83,55,17,Forest);
                ui.Label(list,"Price",f.price+" ฿",396,i*62,81,55,19,Ink,false,TextAnchor.MiddleRight);
            }
            ui.Label(panel,"Total","รวม "+items.Sum(f=>f.price)+" บาท  ·  การ์ดใหม่ "+fresh.Length+" ใบ",20,544,465,58,24,Forest,true);
            ui.Action(panel,"เปิดสมุดสะสม",19,618,470,55,Forest,()=>Album());
        }
        private void Album(string group=null,int index=0)
        {
            catalog??=MissionGenerator.LoadCatalog();
            LoadCollection();
            Begin("สมุดสะสม",GameMenu);
            Title("สมุดสะสมอาหาร","ได้อย่างน้อย 1 ดาวเพื่อเก็บการ์ดในตะกร้า · แตะเงาเพื่อดูแหล่งที่พบ");
            var groups=new[]{(string)null}.Concat(catalog.Select(f=>f.group).Distinct()).ToArray();
            var viewport=ui.Box(page,"หมวดอาหาร",20,218,500,79);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            var tabs=viewport.gameObject.AddComponent<ScrollRect>();
            var strip=ui.Box(viewport,"Tabs",0,0,groups.Length*143,78);
            tabs.viewport=viewport;tabs.content=strip;tabs.vertical=false;tabs.movementType=ScrollRect.MovementType.Clamped;
            for(int i=0;i<groups.Length;i++)
            {
                string key=groups[i];
                var set=catalog.Where(f=>key==null || f.group==key).ToArray();
                int percent=100*set.Count(f=>discovered.Contains(f.id))/set.Length;
                var tab=ui.Action(strip,key??"ทั้งหมด",i*143,0,137,74,key==group?Mint:Soft,()=>Album(key),true).transform;
                ui.Label(tab,"Tab",key??"ทั้งหมด",8,2,121,31,18,Ink,true);
                ui.Label(tab,"Percent",percent+"%",9,30,119,23,16,Forest);
                var track=ui.Panel(tab,"Progress",8,58,120,6,Color.white);
                if(percent>0)ui.Panel(track,"Fill",0,0,120*percent/100,6,Forest);
            }
            strip.anchoredPosition=new Vector2(-Mathf.Clamp(Array.IndexOf(groups,group)*143-176,0,groups.Length*143-500),0);
            var cards=catalog.Where(f=>group==null || f.group==group)
                .OrderByDescending(f=>discovered.Contains(f.id)).ToArray();
            const int perPage=12;
            int pages=(cards.Length+perPage-1)/perPage;
            ui.Action(page,"เครดิตภาพ",400,305,116,38,Soft,ArtCredits);
            ui.Label(page,"Owned",$"{group??"ทั้งหมด"}   {cards.Count(f=>discovered.Contains(f.id))} / {cards.Length} ใบ",25,302,490,42,21,Forest,true);
            int slot=0;
            foreach(var f in cards.Skip(index*perPage).Take(perPage))
            {
                bool own=discovered.Contains(f.id);
                var card=ui.Action(page,"การ์ดสะสม "+f.id,24+slot%3*166,354+slot/3*124,158,116,own?Color.white:Soft,()=>AlbumDetail(f,own),true).transform;
                var icon=ui.Art(card,"Products/"+f.id,39,2,79,79);
                if(!own) icon.color=new Color(0,0,0,.32f);
                ui.Label(card,"Name",own?f.name:"ยังไม่ค้นพบ",5,80,148,32,17,own?Ink:Gray,own,TextAnchor.MiddleCenter);
                slot++;
            }
            ui.Action(page,"‹ ก่อนหน้า",24,864,145,52,Soft,()=>Album(group,index-1)).interactable=index>0;
            ui.Label(page,"Page",$"{index+1} / {pages}",175,864,190,52,22,Ink,true,TextAnchor.MiddleCenter);
            ui.Action(page,"ถัดไป ›",371,864,145,52,Soft,()=>Album(group,index+1)).interactable=index+1<pages;
        }
        private void ArtCredits()
        {
            var panel=Sheet("เครดิตภาพการ์ด",360);
            ui.Label(panel,"Credit","Twemoji graphics © Twitter, Inc. and other contributors. Selected icons resized and composed for FoodFood. CC BY 4.0.",20,85,468,118,22,Ink);
            ui.Action(panel,"ต้นฉบับภาพ",20,235,222,55,Mint,()=>Application.OpenURL("https://github.com/jdecked/twemoji/tree/v16.0.1"));
            ui.Action(panel,"CC BY 4.0",255,235,222,55,Soft,()=>Application.OpenURL("https://creativecommons.org/licenses/by/4.0/"));
        }
        private void AlbumDetail(ShopFood f,bool own)
        {
            var panel=Sheet(own?f.name:"อาหารที่ยังไม่ค้นพบ",415);
            var icon=ui.Art(panel,"Products/"+f.id,183,76,142,142);
            if(!own) icon.color=new Color(0,0,0,.32f);
            string markets=string.Join(" · ",f.markets.Select(m=>MissionGenerator.Markets[m]));
            ui.Label(panel,"Where","พบที่ "+markets,18,224,470,69,21,Forest,true,TextAnchor.MiddleCenter);
            string facts=own?$"{f.quantity} {f.unit} · {f.price} บาท · {f.kcal} kcal\nโปรตีน {f.protein} ก. · น้ำตาล {f.sugar} ก. · ไขมัน {f.fat} ก.\nโซเดียม {f.sodium} มก. · ข้อมูลจำลอง":"ส่งตะกร้าที่มีใบนี้และได้อย่างน้อย 1 ดาว";
            ui.Label(panel,"Details",facts,20,294,468,111,20,Ink,false,TextAnchor.MiddleCenter);
        }
    }
}
