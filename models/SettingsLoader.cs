using Newtonsoft.Json.Linq;
using System.Globalization;

namespace StreamDeckSahkonhinta.Models
{
    /// <summary>
    /// Copies the settings Stream Deck sends into the settings model. Replaces StreamDeckLib's own
    /// loading, which uses Convert.ChangeType and throws on a blank field, or on "7.5" under a
    /// decimal-comma locale such as fi-FI, so that the key never gets drawn. A blank or unreadable
    /// value keeps the model's current value.
    /// </summary>
    public static class SettingsLoader
    {
        public static void Apply(JObject settings, SahkonhintaSettingsModel model)
        {
            if (settings?["settingsModel"] is not JObject values)
            {
                return;
            }

            model.LowPriceThreshold = ReadNumber(values[nameof(model.LowPriceThreshold)], model.LowPriceThreshold);
            model.HighPriceThreshold = ReadNumber(values[nameof(model.HighPriceThreshold)], model.HighPriceThreshold);
            model.LowPriceColor = ReadText(values[nameof(model.LowPriceColor)], model.LowPriceColor);
            model.MediumPriceColor = ReadText(values[nameof(model.MediumPriceColor)], model.MediumPriceColor);
            model.HighPriceColor = ReadText(values[nameof(model.HighPriceColor)], model.HighPriceColor);
        }

        private static double ReadNumber(JToken token, double current)
        {
            var text = token is JValue value
                ? System.Convert.ToString(value.Value, CultureInfo.InvariantCulture)
                : null;

            return double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? number
                : current;
        }

        private static string ReadText(JToken token, string current)
        {
            var text = token is JValue value ? value.Value as string : null;

            return string.IsNullOrWhiteSpace(text) ? current : text;
        }
    }
}
