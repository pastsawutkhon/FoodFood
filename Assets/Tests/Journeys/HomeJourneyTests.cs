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
        int[] original = keys.Select(key => PlayerPrefs.GetInt(key, -1)).ToArray();
        yield return SceneManager.LoadSceneAsync("FoodFoodHome");
        yield return null;
        try
        {
            Click("FoodShopping");
            Click("วิธีเล่น");
            Click("เลือกภารกิจ");
            Click("เริ่มภารกิจ");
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
            submit.onClick.Invoke();
            Assert.AreEqual(Mathf.Max(0, original[0]) + 1, PlayerPrefs.GetInt(keys[0]));
            Click("ลองภารกิจเดิม");
            Assert.IsFalse(GameObject.Find("ส่งตะกร้า").GetComponent<Button>().interactable);
            Assert.AreEqual(cardName, Object.FindFirstObjectByType<GridLayoutGroup>().GetComponentInChildren<Button>().name);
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
