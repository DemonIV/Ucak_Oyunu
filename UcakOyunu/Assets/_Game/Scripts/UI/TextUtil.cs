using System.Text;

namespace UcakOyunu.UI
{
    public static class TextUtil
    {
        /// <summary>Türkçe büyük harf (i→İ, ı→I); cihaz diline bağlı değildir.</summary>
        public static string UpperTr(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                sb.Append(c switch
                {
                    'i' => 'İ',
                    'ı' => 'I',
                    _ => char.ToUpperInvariant(c)
                });
            }
            return sb.ToString();
        }

        /// <summary>12500 → "12.500"</summary>
        public static string Coins(int amount) => amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
    }
}
