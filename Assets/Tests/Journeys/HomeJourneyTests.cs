using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class HomeJourneyTests
{
    [UnityTest]
    public IEnumerator HomeTutorialBasketAndRetry()
    {
        string[] keys = { "FoodFood.Progress.missions", "FoodFood.Progress.stars", "FoodFood.Progress.best0" };
        const string collectionKey="FoodFood.Progress.collection";
        string originalCollection=PlayerPrefs.GetString(collectionKey,"");
        bool hadCollection=PlayerPrefs.HasKey(collectionKey);
        PlayerPrefs.DeleteKey(collectionKey);
        int[] original = keys.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
        yield return SceneManager.LoadSceneAsync("FoodFoodHome");
        yield return null;
        try
        {
            Click("FoodShopping");
            Click("วิธีเล่น");
            Click("เลือกภารกิจ");
            Assert.IsFalse(GameObject.Find("Market label"));
            Assert.AreEqual(492,GameObject.Find("เริ่มภารกิจ").GetComponent<RectTransform>().rect.width);
            Click("เริ่มภารกิจ");
            var market=GameObject.Find("Market name").GetComponent<Text>().text;
            var art=GameObject.Find("MarketPanoramas").GetComponent<RawImage>();
            Assert.IsTrue(art.texture);
            var window=art.uvRect;
            var submit = GameObject.Find("ส่งตะกร้า").GetComponent<Button>();
            Assert.IsFalse(submit.interactable);
            var grid = Object.FindFirstObjectByType<GridLayoutGroup>();
            var card = grid.GetComponentInChildren<Button>();
            var front = card.transform.Find("Flip/Front").gameObject;
            var back = card.transform.Find("Flip/Back").gameObject;
            Assert.IsTrue(front.activeSelf);
            Assert.IsFalse(back.activeSelf);
            card.onClick.Invoke();
            Assert.IsTrue(submit.interactable);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(back.activeSelf);
            Assert.IsFalse(front.activeSelf);
            card.onClick.Invoke();
            yield return null;
            card.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(back.activeSelf);
            card.onClick.Invoke();
            Assert.IsFalse(submit.interactable);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(front.activeSelf);
            Assert.IsFalse(back.activeSelf);
            card.onClick.Invoke();
            string cardName = card.name;
            Click("เทียบก่อนสลับ");
            var candidates=Object.FindFirstObjectByType<GridLayoutGroup>().GetComponentsInChildren<Button>();
            var outgoing=candidates.First(c=>c.name==cardName);
            outgoing.onClick.Invoke();
            var incoming=candidates.First(c=>c.name!=cardName);
            incoming.onClick.Invoke();
            Assert.IsTrue(GameObject.Find("Delta"));
            Click("ยืนยันสลับสินค้า");
            submit=GameObject.Find("ส่งตะกร้า").GetComponent<Button>();
            submit.onClick.Invoke();
            Assert.AreEqual(Mathf.Max(0, original[0]) + 1, PlayerPrefs.GetInt(keys[0]));
            Assert.AreEqual(market,GameObject.Find("Market name").GetComponent<Text>().text);
            Assert.AreEqual(window,GameObject.Find("MarketPanoramas").GetComponent<RawImage>().uvRect);
            var receipt=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name.Contains("ใบเสร็จ"));
            receipt.onClick.Invoke();
            Assert.IsTrue(GameObject.Find("Total"));
            Click("ปิด");
            Click("ลองภารกิจเดิม");
            Assert.AreEqual(market,GameObject.Find("Market name").GetComponent<Text>().text);
            Assert.IsFalse(GameObject.Find("ส่งตะกร้า").GetComponent<Button>().interactable);
            Assert.AreEqual(cardName, Object.FindFirstObjectByType<GridLayoutGroup>().GetComponentInChildren<Button>().name);
            Click("‹  ย้อนกลับ");
            Click("สมุดสะสมอาหาร");
            Click("ผัก");
            Assert.IsTrue(GameObject.Find("Percent"));
            var entry=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name.StartsWith("การ์ดสะสม"));
            entry.onClick.Invoke();
            Assert.IsTrue(GameObject.Find("Where"));
            Click("ปิด");
            Click("‹  ย้อนกลับ");
            Click("‹  ย้อนกลับ");
            Click("FoodCompare");
            Click("โปรไฟล์ของฉัน");
            Assert.IsTrue(GameObject.Find("BMI"));
        }
        finally
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (original[i] < 0) PlayerPrefs.DeleteKey(keys[i]);
                else PlayerPrefs.SetInt(keys[i], original[i]);
            }
            if(hadCollection)PlayerPrefs.SetString(collectionKey,originalCollection);
            else PlayerPrefs.DeleteKey(collectionKey);
            PlayerPrefs.Save();
        }
    }

    private static void Click(string name)
    {
        var button = GameObject.Find(name).GetComponent<Button>();
        Assert.IsTrue(button.interactable, name);
        button.onClick.Invoke();
    }
}
