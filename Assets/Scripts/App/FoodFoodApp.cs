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
        private Image homeBackdrop;
        private static readonly Color HomeGreen = Hex("#142D27");
        private CancellationTokenSource pageLife;
        private int version;
        private AudioSource sounds;
        private AudioClip tick;
        private bool soundOn;
        private void Start()
        {
            font=Font.CreateDynamicFontFromOSFont(new[]{"Leelawadee UI","Tahoma","Noto Sans Thai"},32);
            ui=new FoodUI(font);
            sounds = gameObject.AddComponent<AudioSource>();
            sounds.playOnAwake = false;
            tick = Resources.Load<AudioClip>("FoodAudio/tap");
            soundOn = PlayerPrefs.GetInt("FoodFood.Sound", 1) != 0;
            var backdrop = ui.Box(transform, "Home backdrop", 0, 0, 0, 0);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            homeBackdrop = backdrop.gameObject.AddComponent<Image>();
            homeBackdrop.color = HomeGreen;
            homeBackdrop.raycastTarget = false;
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
            homeBackdrop.enabled = false;
            page=ui.Box(stage,name,0,0,540,960);
            var fade=page.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(Fade(fade));
            if(back!=null)
            {
                var band = ui.Box(page, "Navigation", 0, 0, 540, 71).gameObject.AddComponent<Image>();
                band.color = Ink;
                band.raycastTarget = false;
                ui.Action(page,"‹  ย้อนกลับ",24,13,140,44,Mint,()=>back());
            }
        }
        private IEnumerator Fade(CanvasGroup group)
        {
            var rect = (RectTransform)group.transform;
            for(float t=0;t<1;t+=Time.unscaledDeltaTime/.18f)
            {
                if(!group) yield break;
                float offset = (1-t)*(1-t);
                rect.anchoredPosition = Vector2.down*(9*offset);
                group.alpha = 1-.35f*offset;
                yield return null;
            }
            if(group){group.alpha=1;rect.anchoredPosition=Vector2.zero;}
        }
        private void Chime(float pitch)
        {
            if (!soundOn || !tick) return;
            sounds.pitch = pitch;
            sounds.PlayOneShot(tick, .26f);
        }
        private IEnumerator EaseWidth(RectTransform bar,float width,float duration)
        {
            float initial = bar.sizeDelta.x;
            for(float t=0;t<1f;t+=Time.unscaledDeltaTime/duration)
            {
                if (!bar) yield break;
                bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Lerp(initial,width,1-(1-t)*(1-t)));
                yield return null;
            }
            if(bar)bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
        }
        private Text Title(string title,string sub)
        {
            var t=ui.DisplayLabel(page,"Title",title,28,81,482,58,39,Ink,true);
            ui.Label(page,"Subtitle",sub,30,141,480,66,22,Gray);return t;
        }
        public void Home()
        {
            Begin("FoodFood Home");
            homeBackdrop.enabled = true;
            Color cream = Hex("#F7F3DD");
            Color lime = Hex("#DAF581");
            var poster = ui.Box(page, "Poster", 0, 0, 540, 960);
            var background = poster.gameObject.AddComponent<Image>();
            background.color = HomeGreen;
            background.raycastTarget = false;
            poster.gameObject.AddComponent<RectMask2D>();

            // Set the two lines independently so the offset stays fixed at every resolution.
            PosterWord(poster, "Food", 21, 63, cream);
            PosterWord(poster, "Food", 40, 159, lime);
            var slices = ui.Art(poster, "home-slices", 240, 18, 332, 418).rectTransform;
            StartCoroutine(FloatSlices(slices));
            ui.DisplayLabel(poster, "Tagline", "เลือกกินอย่างเข้าใจ", 29, 312, 260, 62, 28, cream, true);
            var divider = ui.Box(poster, "Divider", 26, 440, 488, 2).gameObject.AddComponent<Image>();
            divider.color = Hex("#668276");
            divider.raycastTarget = false;
            ui.DisplayLabel(poster, "Choose mode", "เลือกโหมด", 28, 451, 300, 50, 23, cream);
            var sound = ui.Action(poster, "เสียง", 375, 454, 142, 45, Soft, () => {}, true);
            var soundLabel = ui.DisplayLabel(sound.transform,"Sound status",soundOn ? "เสียง · เปิด" : "เสียง · ปิด",
                4,0,134,45,19,Forest,true,TextAnchor.MiddleCenter);
            sound.onClick.AddListener(() => {
                soundOn = !soundOn;
                PlayerPrefs.SetInt("FoodFood.Sound",soundOn ? 1 : 0);
                PlayerPrefs.Save();
                soundLabel.text = soundOn ? "เสียง · เปิด" : "เสียง · ปิด";
                Chime(1f);
            });

            HomeMode(poster, "FoodShopping", "จัดตะกร้าให้ตรงโจทย์ ลุ้นสามดาว", "เลือกภารกิจ",
                "home-cards", 516, lime, GameMenu);
            HomeMode(poster, "FoodCompare", "เทียบฉลากอาหารตามเป้าหมายของคุณ", "ค้นหาสินค้า",
                "home-scan", 731, Hex("#F3D8C7"), () => SearchPage());
        }

        private void PosterWord(RectTransform parent, string word, int x, int y, Color color)
        {
            var title = ui.Box(parent, "Wordmark", x, y, 320, 118).gameObject.AddComponent<TextMeshProUGUI>();
            title.text = word;
            title.fontSize = 108;
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = -6;
            title.color = color;
            title.raycastTarget = false;
        }

        private IEnumerator FloatSlices(RectTransform slices)
        {
            Vector2 origin = slices.anchoredPosition;
            float time = 0;
            while (slices && slices.gameObject.activeInHierarchy)
            {
                slices.anchoredPosition = origin + Vector2.up * (4f * Mathf.Sin(time));
                time += Time.unscaledDeltaTime * 1.35f;
                yield return null;
            }
        }

        private void HomeMode(RectTransform parent, string mode, string description, string action,
            string motif, int y, Color color, UnityEngine.Events.UnityAction open)
        {
            var tile = ui.Action(parent, mode, 22, y, 496, 196, color, open, true).transform;
            ui.Label(tile, "Mode", mode, 19, 8, 357, 66, 43, Ink, true);
            ui.DisplayLabel(tile, "Description", description, 21, 78, 389, 43, 22, Ink);
            ui.Art(tile, motif, 382, 10, 97, 86);
            var rule = ui.Box(tile, "Divider", 21, 132, 454, 1.5f).gameObject.AddComponent<Image>();
            rule.color = new Color(.10f, .20f, .15f, .4f);
            rule.raycastTarget = false;
            ui.DisplayLabel(tile, "Action", action, 22, 138, 340, 49, 23, Ink, true);
            ui.Label(tile, "Arrow", "→", 414, 137, 61, 49, 34, Ink, true, TextAnchor.MiddleRight);
        }
    }
}
