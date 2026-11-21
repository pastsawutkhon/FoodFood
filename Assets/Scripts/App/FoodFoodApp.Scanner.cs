using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using FoodFood.Products;
using static FoodFood.App.FoodUI;

namespace FoodFood.App
{
    public sealed partial class FoodFoodApp
    {
        private WebCamTexture webcam;
        private void StopCamera()
        {
            if(!webcam)return;
            if(webcam.isPlaying)webcam.Stop();
            Destroy(webcam);webcam=null;
        }
        private async void ScanPage()
        {
            Begin("สแกนบาร์โค้ด",()=>SearchPage());Title("สแกนบาร์โค้ด","วางบาร์โค้ดให้อยู่กลางภาพ ให้แสงส่องถึงและถือกล้องให้นิ่ง");
            var status=ui.Label(page,"Camera status","กำลังเปิดกล้อง…",26,605,485,90,22,Ink);
            ui.Action(page,"กรอกบาร์โค้ดด้วยตนเอง",24,738,492,61,Mint,()=>SearchPage());
            var token=pageLife.Token;
            var auth=Application.RequestUserAuthorization(UserAuthorization.WebCam);
            while(!auth.isDone && !token.IsCancellationRequested)await Awaitable.NextFrameAsync();
            if(token.IsCancellationRequested)return;
            var devices=WebCamTexture.devices;
            if(!Application.HasUserAuthorization(UserAuthorization.WebCam)||devices.Length==0){status.text="ไม่พบกล้องที่เข้าถึงได้บนเครื่องนี้";return;}
            try
            {
                webcam=new WebCamTexture(devices[0].name,640,480,15);webcam.Play();
                var preview=ui.Box(page,"Preview",24,222,492,369).gameObject.AddComponent<RawImage>();
                preview.texture=webcam;
                // Guides stay upright while the camera texture rotates with the device.
                for (int side=0; side<2; side++)
                for (int edge=0; edge<2; edge++)
                {
                    int x=side==0?121:416, y=edge==0?355:453;
                    ui.Panel(page,"Guide",side==0?x:x-21,y,24,3,Mint);
                    ui.Panel(page,"Guide",x,edge==0?y:y-16,3,19,Mint);
                }
                var reader = new BarcodeFrameDecoder();
                float started=Time.realtimeSinceStartup, next=0;
                while(!token.IsCancellationRequested)
                {
                    await Awaitable.NextFrameAsync();
                    if(token.IsCancellationRequested)return;
                    if(!webcam.didUpdateThisFrame || webcam.width<=16)
                    {
                        if(Time.realtimeSinceStartup-started>8){status.text="กล้องยังไม่ส่งภาพ ตรวจสอบการเชื่อมต่อหรือลองกรอกรหัส";}continue;
                    }
                    started=Time.realtimeSinceStartup;
                    if(started<next)continue;
                    next=started+.4f;int width=webcam.width,height=webcam.height;
                    float fit=Mathf.Min(492f/width,369f/height);
                    preview.rectTransform.sizeDelta=new Vector2(width*fit,height*fit);
                    preview.rectTransform.pivot=new Vector2(.5f,.5f);
                    preview.rectTransform.anchoredPosition=new Vector2(270,-406);
                    preview.rectTransform.localEulerAngles=new Vector3(0,0,-webcam.videoRotationAngle);
                    preview.uvRect=webcam.videoVerticallyMirrored?new Rect(0,1,1,-1):new Rect(0,0,1,1);
                    var pixels=webcam.GetPixels32();
                    string result = await Task.Run(() => reader.Decode(pixels, width, height));
                    if(token.IsCancellationRequested)return;
                    if(result!=null){AcceptScannedBarcode(result);return;}
                    status.text="กำลังอ่านบาร์โค้ด…";
                }
            }catch(Exception){if(!token.IsCancellationRequested){StopCamera();status.text="เปิดกล้องหรืออ่านภาพไม่ได้ โปรดกรอกบาร์โค้ด";}}
        }
    }
}
