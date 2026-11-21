using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using FoodFood.Products;
using FoodFood.LocalAI;
using static FoodFood.App.FoodUI;

namespace FoodFood.App
{
    public sealed partial class FoodFoodApp
    {
        private HealthProfile profile;
        private ProductData first,second,found;
        private InputField barcode;
        private Text searchStatus;
        private Button search;
        private string lastCode="5449000000996";
        private bool servingBasis;
        private readonly Dictionary<string,Texture2D> photos=new();
        private readonly Dictionary<string,string> explanations=new();
        private static readonly string[] Activity={"ไม่ระบุ","เคลื่อนไหวน้อย","เคลื่อนไหวปานกลาง","เคลื่อนไหวมาก"};
        private void LoadProfile()
        {
            try { profile=JsonUtility.FromJson<HealthProfile>(PlayerPrefs.GetString("FoodFood.Profile","{}"))??new HealthProfile(); }
            catch(ArgumentException){profile=new HealthProfile();}
            profile.goal=Mathf.Clamp(profile.goal,0,4);profile.activity=Mathf.Clamp(profile.activity,0,3);
        }
        private void SaveProfile(){PlayerPrefs.SetString("FoodFood.Profile",JsonUtility.ToJson(profile));PlayerPrefs.Save();}
        private void ProfilePage()
        {
            Begin("โปรไฟล์",()=>SearchPage());
            CompareHeading("โปรไฟล์ของคุณ", "กรอกเพื่อดู BMI หรือข้ามไปเทียบฉลากได้", "home-slices");
            var fields=new InputField[3];string[] labels={"อายุ (ปี)","ส่วนสูง (ซม.)","น้ำหนัก (กก.)"};
            float[] values={profile.age,profile.height,profile.weight};
            for(int i=0;i<3;i++)
            {
                int y=222+i*75;
                ui.DisplayLabel(page,"Field label",labels[i],28,y,208,54,22,Ink,true);
                fields[i]=ui.Field(page,labels[i],values[i]>0?values[i].ToString(CultureInfo.InvariantCulture):"",242,y,270,54);
            }
            int activity=profile.activity,goal=profile.goal;
            Button activityButton=null,goalButton=null;
            activityButton=ui.Action(page,"กิจกรรม · "+Activity[activity],24,465,492,56,Soft,()=>{
                activity=(activity+1)%Activity.Length;activityButton.GetComponentInChildren<Text>().text="กิจกรรม · "+Activity[activity];});
            goalButton=ui.Action(page,"เป้าหมาย · "+RecommendationEngine.Goals[goal],24,536,492,56,Mint,()=>{
                goal=(goal+1)%5;goalButton.GetComponentInChildren<Text>().text="เป้าหมาย · "+RecommendationEngine.Goals[goal];});
            var bmiPanel=ui.Panel(page,"BMI panel",24,610,492,111,Soft);
            var message=ui.Label(bmiPanel,"BMI",profile.Valid?profile.Context:"กรอกข้อมูลครบเพื่อดู BMI หรือเลือกเฉพาะเป้าหมายได้",15,0,462,111,22,Ink);
            ui.Label(page,"Reference","อ้างอิงเกณฑ์ BMI ผู้ใหญ่อายุ 20 ปีขึ้นไปของ CDC",28,724,480,52,17,Gray);
            ui.Action(page,"บันทึกโปรไฟล์",24,789,492,61,Forest,()=>{
                var candidate=new HealthProfile{activity=activity,goal=goal};
                bool empty=Array.TrueForAll(fields,f=>string.IsNullOrWhiteSpace(f.text));
                if(!empty && !(int.TryParse(fields[0].text,out candidate.age) &&
                    float.TryParse(fields[1].text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out candidate.height) &&
                    float.TryParse(fields[2].text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out candidate.weight) && candidate.Valid))
                {message.text="ตรวจสอบอายุ (2–120 ปี) ส่วนสูง (40–260 ซม.) และน้ำหนัก (3–500 กก.)";return;}
                profile=candidate;SaveProfile();message.text="บันทึกแล้ว · "+profile.Context;
                bmiPanel.GetComponent<Image>().color=Mint;Chime(1.2f);
            });
            ui.Action(page,"ไปเปรียบเทียบสินค้า",24,864,492,52,Soft,()=>SearchPage());
        }

        private void SearchPage(string status=null)
        {
            Begin("FoodCompare Search",Home);
            ui.Action(page,"โปรไฟล์ของฉัน",338,18,178,44,Mint,ProfilePage);
            CompareHeading("FoodCompare","ค้นหาบาร์โค้ด แล้วเลือกสินค้าสองชิ้นมาเทียบกัน","home-scan");
            barcode=ui.Field(page,"Barcode",lastCode,24,211,340,60);
            search=ui.Action(page,"ค้นหา",376,211,140,60,Forest,()=>Lookup());
            ui.Action(page,"สแกนบาร์โค้ด",24,284,236,49,Soft,ScanPage);
            ui.Action(page,"ตัวอย่างสินค้า",272,284,244,49,Soft,()=>{
                lastCode=barcode.text=="5449000000996"?"5449000131805":"5449000000996";barcode.text=lastCode;Lookup();
            });
            searchStatus=ui.Label(page,"Status",status??"ข้อมูลผลิตภัณฑ์จาก Open Food Facts",26,341,486,52,18,Gray);
            if(found!=null)
            {
                var p=ui.Panel(page,"Product",24,402,492,229,Color.white);
                ProductImage(p,found,12,12,88);
                ui.Label(p,"Name",found.Identity.Name??"ไม่ระบุชื่อ",112,8,365,70,25,Ink,true);
                ui.Label(p,"Brand",found.Identity.Brand??"ไม่ระบุแบรนด์",112,78,365,37,17,Gray);
                ui.Label(p,"Details",found.Identity.Barcode+"   •   "+(found.Quantities.PackageLabel??"ไม่ระบุขนาดบรรจุ")+"\nหน่วยบริโภค "+(found.Quantities.ServingLabel??"ไม่ระบุ"),12,114,465,60,18,Ink);
                ui.Action(p,"เลือกเป็น A",12,177,220,43,Mint,()=>{first=found;SearchPage("เลือกสินค้า A แล้ว");});
                ui.Action(p,"เลือกเป็น B",246,177,233,43,Coral,()=>{second=found;SearchPage("เลือกสินค้า B แล้ว");});
            }
            else
            {
                var empty = ui.Panel(page,"Lookup guide",24,402,492,229,Soft);
                ui.Art(empty,"home-scan",18,54,135,119);
                ui.DisplayLabel(empty,"Scan guide","ใช้เลขใต้บาร์โค้ด\nบนบรรจุภัณฑ์",170,30,302,102,27,Ink,true);
                ui.DisplayLabel(empty,"Sample hint","หรือแตะ “ตัวอย่างสินค้า”\nเพื่อลองเปรียบเทียบ",170,130,300,80,21,Gray);
            }
            CompareSlot(24,"A",first,Mint);
            CompareSlot(275,"B",second,Coral);
            var compare=ui.Action(page,"เปรียบเทียบสินค้า",24,779,492,64,Forest,ComparePage);
            compare.interactable=first!=null && second!=null && first.Identity.Barcode!=second.Identity.Barcode;
            ui.Action(page,"แหล่งข้อมูล Open Food Facts · ODbL / ภาพ CC BY-SA",24,860,492,46,Soft,
                ()=>Application.OpenURL(found?.Source.ProductUrl??"https://world.openfoodfacts.org/terms-of-use"));
        }
        private void CompareHeading(string title,string subtitle,string art)
        {
            var header = ui.Panel(page,"Compare header",24,80,492,119,Hex("#E1EBDF"));
            ui.DisplayLabel(header,"Title",title,15,4,360,62,38,Forest,true);
            ui.DisplayLabel(header,"Subtitle",subtitle,16,66,366,47,20,Ink);
            if (art == "home-slices") ui.Art(header,art,392,3,90,113);
            else ui.Art(header,art,391,12,92,81);
        }
        private void CompareSlot(int x,string side,ProductData product,Color accent)
        {
            var slot=ui.Panel(page,"Slot "+side,x,647,241,113,Ink);
            var badge=ui.Panel(slot,"Marker",12,10,34,33,accent);
            ui.Label(badge,"Side",side,0,0,34,33,20,Ink,true,TextAnchor.MiddleCenter);
            ui.Label(slot,"Slots",product?.Identity.Name??"ยังไม่ได้เลือก",12,47,217,60,22,Color.white,true);
        }
        public void AcceptScannedBarcode(string value)
        {
            if(!ProductBarcode.IsValid(value))return;
            lastCode=value;SearchPage();Lookup();
        }
        private async void Lookup()
        {
            lastCode=barcode.text.Trim();found=null;SearchPage("กำลังค้นหาข้อมูล…");int at=version;
            search.interactable=false;
            var result=await ProductRepository.Shared.FindByBarcodeAsync(lastCode);
            if(this==null||at!=version)return;
            found=result.Product;
            string message=result.Status switch{
                ProductLookupStatus.Success => result.Access==ProductAccess.Live?"พบสินค้า · ข้อมูลออนไลน์":"พบสินค้า · ข้อมูลที่บันทึกไว้",
                ProductLookupStatus.InvalidBarcode=>"บาร์โค้ดไม่ถูกต้อง ตรวจสอบตัวเลขอีกครั้ง",
                ProductLookupStatus.NotFound=>"ไม่พบสินค้าที่ตรงกับบาร์โค้ดนี้",
                ProductLookupStatus.Timeout=>"หมดเวลารอ ลองค้นหาอีกครั้ง",
                ProductLookupStatus.RateLimited=>"คำขอถี่เกินไป โปรดลองภายหลัง", _=>"เชื่อมต่อฐานข้อมูลไม่ได้ โปรดลองอีกครั้ง"};
            SearchPage(message);
            if(found!=null)Chime(1.15f);
            if(found!=null && found.Identity.ImageUrl==null && result.Access!=ProductAccess.Live)
            {
                ui.Action(page,"อัปเดตข้อมูลและภาพ",24,912,492,40,Soft,RefreshProduct);
            }
        }
        private async void RefreshProduct()
        {
            int at=version;var code=found.Identity.Barcode;searchStatus.text="กำลังอัปเดต…";
            var r=await ProductRepository.Shared.FindByBarcodeAsync(code,true);
            if(this==null||at!=version)return;
            found=r.Product;SearchPage(r.Access==ProductAccess.Live?"อัปเดตจาก Open Food Facts แล้ว":"ยังอัปเดตข้อมูลไม่ได้");
        }
        private async void ProductImage(Transform parent,ProductData product,int x,int y,int size)
        {
            var frame=ui.Panel(parent,"ภาพสินค้า",x,y,size,size,Soft);
            var placeholder=ui.Label(frame,"Placeholder","สินค้า",2,0,size-4,size,17,Gray,false,TextAnchor.MiddleCenter);
            string url=product.Identity.ImageUrl;
            if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https" ||
                !(uri.Host=="openfoodfacts.org"||uri.Host.EndsWith(".openfoodfacts.org",StringComparison.OrdinalIgnoreCase)))return;
            var token=pageLife.Token;
            if(!photos.TryGetValue(url,out var texture))
            {
                using var request=UnityWebRequestTexture.GetTexture(url);request.timeout=8;
                var op=request.SendWebRequest();
                while(!op.isDone){if(token.IsCancellationRequested){request.Abort();return;}await Awaitable.NextFrameAsync();}
                if(token.IsCancellationRequested||request.result!=UnityWebRequest.Result.Success)return;
                texture=DownloadHandlerTexture.GetContent(request);
                if(photos.TryGetValue(url,out var existing)){Destroy(texture);texture=existing;}else photos[url]=texture;
            }
            if(!frame)return;placeholder.enabled=false;
            float scale=(size-8f)/Mathf.Max(texture.width,texture.height);
            float w=texture.width*scale,h=texture.height*scale;
            var image=ui.Box(frame,"Photo",(size-w)/2,(size-h)/2,w,h).gameObject.AddComponent<RawImage>();
            image.texture=texture;image.raycastTarget=false;
        }
        private void ComparePage()
        {
            Begin("FoodCompare Comparison",()=>SearchPage());
            ui.DisplayLabel(page,"Title","เทียบฉลาก",25,73,360,55,35,Ink,true);
            ui.Art(page,"home-scan",443,73,63,55);
            ProductData[] products={first,second};
            for(int i=0;i<2;i++)
            {
                var p=ui.Panel(page,"สินค้า "+(i==0?"A":"B"),24+i*251,137,240,158,i==0?Mint:Coral);
                ProductImage(p,products[i],9,8,55);
                ui.Label(p,"Name",(i==0?"A  ":"B  ")+(products[i].Identity.Name??"ไม่ระบุชื่อ"),70,3,163,66,20,Ink,true);
                ui.Label(p,"Identity",(products[i].Identity.Brand??"")+"\n"+products[i].Identity.Barcode+"\nหน่วยบริโภค "+(products[i].Quantities.ServingLabel??"ไม่ระบุ"),8,73,225,78,16,Ink);
            }
            var r=RecommendationEngine.Compare(first,second,profile.goal,servingBasis);
            ui.Action(page,servingBasis?"ฐาน · ต่อหน่วยบริโภค":"ฐาน · ต่อ 100 กรัม / มล.",24,309,245,48,Soft,()=>{servingBasis=!servingBasis;ComparePage();});
            ui.Action(page,"เป้าหมาย · "+RecommendationEngine.Goals[profile.goal],280,309,236,48,Mint,()=>{profile.goal=(profile.goal+1)%5;SaveProfile();ComparePage();});
            ui.Label(page,"Basis",r.Comparable?"ฐานเปรียบเทียบ":"ฐานต่างกัน",26,470,175,38,18,Gray);
            for(int column=0;column<2;column++)
            {
                var u=products[column].Nutrition.Per100Unit;
                string basis=servingBasis?"หน่วยบริโภค":u==QuantityUnit.Gram?"100 ก.":u==QuantityUnit.Milliliter?"100 มล.":"ไม่ระบุ";
                ui.Label(page,"Column basis",(column==0?"A":"B")+" · "+basis,215+column*149,470,140,38,17,Gray,true);
            }
            for(int j=0;j<5;j++)
            {
                int y=512+j*43;
                if (j%2==0) ui.Panel(page,"Metric row",24,y-2,492,40,Soft);
                ui.Label(page,"Metric",RecommendationEngine.Names[j]+" ("+RecommendationEngine.Units[j]+")",27,y,185,32,18,Ink);
                for(int i=0;i<2;i++)
                {
                    var v=i==0?r.A[j]:r.B[j];int x=215+i*149;
                    ui.Label(page,"Value",v?.ToString("0.###")??"ไม่ระบุ",x,y,140,28,19,Ink,true);
                    if(r.Comparable && v.HasValue)
                    {
                        decimal max=Math.Max(r.A[j]??0,r.B[j]??0);
                        if(max>0 && v>0)
                        {
                            var bar = ui.Panel(page,"Bar",x,y+30,0,5,i==0?Forest:Coral);
                            StartCoroutine(EaseWidth(bar,(float)(122*v/max),.26f));
                        }
                    }
                }
            }
            var summaryPanel=ui.Panel(page,"Comparison result",24,365,492,103,Ink);
            ui.Label(summaryPanel,"Recommendation",string.IsNullOrEmpty(r.Tradeoff) ? r.Summary : r.Summary+"\n"+r.Tradeoff,12,2,468,99,22,Mint,true);
            ui.Label(page,"BMI context",profile.Context,26,742,488,63,17,Gray);
            var explanation=ui.Label(page,"AI status","",26,865,488,80,19,Ink);
            int metric=r.Focus;
            if(metric<0)
            {
                for(int j=0;j<5;j++)
                    if(r.A[j].HasValue && r.B[j].HasValue && (metric<0 || r.A[j]!=r.B[j]))
                    {metric=j;if(r.A[j]!=r.B[j])break;}
            }
            if(r.Comparable && metric>=0 && r.A[metric].HasValue && r.B[metric].HasValue)
            {
                Button aiButton=null;
                aiButton=ui.Action(page,"อ่านคำอธิบายจาก AI ในเครื่อง",24,808,492,50,Mint,()=>{aiButton.interactable=false;Explain(r,metric,explanation,aiButton);});
            }
        }
        private async void Explain(Recommendation r,int i,Text output,Button button)
        {
            string key=$"{first.Identity.Barcode}|{second.Identity.Barcode}|{r.Basis}|{r.Focus}|{r.A[i]}|{r.B[i]}|{r.Tradeoff}";
            if(explanations.TryGetValue(key,out var cached)){output.text="AI · "+cached;return;}
            output.text="กำลังขอคำอธิบายจาก LM Studio…";
            string side=r.Winner==1?"เอ":"บี";
            string line=r.Winner==0?"ทั้งสองสินค้ามี"+RecommendationEngine.Names[i]+"เท่ากันในฐานที่เลือก":
                "สินค้า"+side+"ตรงกับเป้าหมายมากกว่า เพราะมี"+RecommendationEngine.Names[i]+(i==2?"มากกว่า":"น้อยกว่า")+"อีกสินค้าในฐานที่เลือก";
            if(r.Focus<0 && r.A[i]!=r.B[i])
                line=(r.A[i]>r.B[i]?"สินค้าเอ":"สินค้าบี")+"มี"+RecommendationEngine.Names[i]+"มากกว่าเมื่อเทียบในฐานเดียวกัน";
            string tradeoff=r.Focus<0?null:r.SpokenTradeoff?.Replace("สินค้า A","สินค้าเอ").Replace("สินค้า B","สินค้าบี");
            string[] approved={line,line+" "+(tradeoff??"ควรดูสารอาหารอื่นประกอบด้วย")};
            var comparison=new NutritionComparison(RecommendationEngine.Names[i],RecommendationEngine.Units[i],r.Basis,"สินค้าเอ",r.A[i].Value,"สินค้าบี",r.B[i].Value);
            try
            {
                var result=await GetComponent<LocalAIService>().ExplainAsync(comparison,pageLife.Token,approved);
                if(!output)return;
                if(result.UsedFallback){output.text="AI ยังไม่พร้อม · "+line;button.interactable=true;}
                else{explanations[key]=result.Explanation;output.text="AI · "+result.Explanation;}
            }catch(OperationCanceledException){}
        }
    }
}
