using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FoodFood.LocalAI
{
    public sealed class LocalAITestView : MonoBehaviour
    {
        [SerializeField] private LocalAIService service;
        [SerializeField] private InputField comparisonInput;
        [SerializeField] private Button sendButton;
        [SerializeField] private Text facts;
        [SerializeField] private Text status;
        [SerializeField] private Text explanation;

        private Font thaiFont;

        private void Awake()
        {
            thaiFont = Font.CreateDynamicFontFromOSFont(new[] { "Leelawadee UI", "Tahoma", "Noto Sans Thai", "Thonburi" }, 24);
            if (thaiFont != null)
            {
                comparisonInput.textComponent.font = thaiFont;
                facts.font = thaiFont;
                explanation.font = thaiFont;
            }
        }

        private void OnDestroy()
        {
            if (thaiFont != null)
                Destroy(thaiFont);
        }

        public async void RequestExplanation()
        {
            if (!sendButton.interactable)
                return;

            facts.text = string.Empty;
            explanation.text = string.Empty;

            NutritionComparison comparison;
            try
            {
                comparison = ReadComparison(comparisonInput.text);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or OverflowException)
            {
                status.text = $"Input error. {exception.Message}";
                return;
            }

            facts.text = comparison.FormatFacts();
            status.text = "Waiting for LM Studio…";
            sendButton.interactable = false;
            comparisonInput.interactable = false;

            try
            {
                LocalAIService.Result result = await service.ExplainAsync(comparison, destroyCancellationToken);
                explanation.text = result.Explanation;
                status.text = result.UsedFallback ? $"Fallback explanation. {result.Error}" : "Thai explanation from LM Studio";
            }
            catch (OperationCanceledException)
            {
                // Unity cancels the request when the view is destroyed.
            }
            finally
            {
                if (this != null && !destroyCancellationToken.IsCancellationRequested)
                {
                    comparisonInput.interactable = true;
                    sendButton.interactable = true;
                }
            }
        }

        private static NutritionComparison ReadComparison(string json)
        {
            using var reader = new JsonTextReader(new StringReader(json))
            {
                FloatParseHandling = FloatParseHandling.Decimal,
                DateParseHandling = DateParseHandling.None
            };
            var data = JObject.Load(reader);
            if (reader.Read())
                throw new JsonReaderException("Enter one JSON object.");

            return new NutritionComparison(
                ReadText(data, "nutrient"), ReadText(data, "unit"), ReadText(data, "basis"),
                ReadText(data, "firstFood"), ReadValue(data, "firstValue"),
                ReadText(data, "secondFood"), ReadValue(data, "secondValue"));
        }

        private static string ReadText(JObject data, string field)
        {
            if (data[field]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)data[field]))
                throw new ArgumentException($"{field} must be a non-empty string.");

            return (string)data[field];
        }

        private static decimal ReadValue(JObject data, string field)
        {
            if (data[field]?.Type is not (JTokenType.Integer or JTokenType.Float))
                throw new ArgumentException($"{field} must be a number.");

            return (decimal)data[field];
        }
    }
}
