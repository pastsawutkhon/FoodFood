using System;
using UnityEngine;
using UnityEngine.UI;

namespace FoodFood.App
{
    public sealed class FoodUI
    {
        public static readonly Color Ink = Hex("#202C29"), Forest = Hex("#1D624C"), Mint = Hex("#BCE8CE"),
            Coral = Hex("#FFAD96"), Gold = Hex("#F4C969"), Paper = Hex("#F7F8F3"), Soft = Hex("#E9EFE6"), Gray = Hex("#52665D");
        private readonly Font font;
        private readonly Font displayFont;
        private readonly Sprite rounded;
        private readonly GameObject buttonPrefab, cardPrefab;
        public FoodUI(Font font)
        {
            this.font = font;
            displayFont = Resources.Load<Font>("FoodFonts/Prompt-Medium");
            var tex = Resources.Load<Texture2D>("FoodArt/round");
            rounded = Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(12,12,12,12));
            buttonPrefab = Resources.Load<GameObject>("FoodUI/Button");
            cardPrefab = Resources.Load<GameObject>("FoodUI/ProductCard");
        }
        public void Dispose() => UnityEngine.Object.Destroy(rounded);
        public static Color Hex(string s) { ColorUtility.TryParseHtmlString(s,out var c); return c; }
        public RectTransform Box(Transform parent,string name,float x,float y,float w,float h, GameObject prefab=null)
        {
            var obj = prefab ? UnityEngine.Object.Instantiate(prefab,parent,false) : new GameObject(name,typeof(RectTransform));
            obj.name=name;
            var rect=(RectTransform)obj.transform;
            if(!prefab) rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(x,-y); rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        public Image Paint(RectTransform rect,Color color)
        {
            var image=rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite=rounded; image.type=Image.Type.Sliced; image.color=color;
            image.raycastTarget=false;
            return image;
        }
        public RectTransform Panel(Transform p,string name,int x,int y,int w,int h,Color color)
        {
            var rect=Box(p,name,x,y,w,h); Paint(rect,color); return rect;
        }
        public Text Label(Transform p,string name,string value,int x,int y,int w,int h,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var t=Box(p,name,x,y,w,h).gameObject.AddComponent<Text>();
            t.font=font;t.text=value;t.color=color;t.fontSize=size;t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            t.supportRichText=false;t.alignment=align;t.raycastTarget=false;
            t.resizeTextForBestFit=true;t.resizeTextMinSize=Math.Min(15,size);t.resizeTextMaxSize=size;
            return t;
        }
        public Button Action(Transform p,string title,int x,int y,int w,int h,Color color,UnityEngine.Events.UnityAction callback,bool card=false)
        {
            var r=Box(p,title,x,y,w,h,card?cardPrefab:buttonPrefab);
            var img=Paint(r,color);img.raycastTarget=true;
            var b=r.GetComponent<Button>() ?? r.gameObject.AddComponent<Button>();
            b.targetGraphic=img;b.onClick.AddListener(callback);
            if(!card) DisplayLabel(r,"Label",title,8,2,w-16,h-4,21,color==Forest?Color.white:Ink,true,TextAnchor.MiddleCenter);
            return b;
        }
        public Text DisplayLabel(Transform parent,string name,string value,int x,int y,int w,int h,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var text = Label(parent,name,value,x,y,w,h,size,color,bold,align);
            if (displayFont) text.font = displayFont;
            return text;
        }
        public InputField Field(Transform p,string name,string value,int x,int y,int w,int h)
        {
            var r=Panel(p,name,x,y,w,h,Color.white);
            var f=r.gameObject.AddComponent<InputField>();f.targetGraphic=r.GetComponent<Image>();f.targetGraphic.raycastTarget=true;
            f.textComponent=Label(r,"Value",value,14,0,w-28,h,23,Ink);
            f.text=value; f.characterLimit=32;return f;
        }
        public RawImage Art(Transform p,string key,int x,int y,int w,int h)
        {
            var art=Box(p,key,x,y,w,h).gameObject.AddComponent<RawImage>();
            art.texture=Resources.Load<Texture2D>("FoodArt/"+key); art.raycastTarget=false;return art;
        }
        public RectTransform Scroll(Transform p,int top,int height,int contentHeight)
        {
            var viewport=Box(p,"รายการสินค้า",0,top,540,height);
            viewport.gameObject.AddComponent<RectMask2D>();
            var bg=viewport.gameObject.AddComponent<Image>();bg.color=Color.clear;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            var content=Box(viewport,"Cards",0,0,540,contentHeight);
            scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=36;
            return content;
        }
    }
}
