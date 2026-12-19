using System.Collections.Generic;
using System.Linq;
using System.Text;
using UcakOyunu.Data;

namespace UcakOyunu.UI
{
    /// <summary>
    /// Krediler ekranının metni. CC BY lisanslı modeller yazar + link + lisans + değişiklik notu ister;
    /// kaynak <see cref="AircraftData.modelCredit"/>, liste Assets/ThirdParty/LICENSES.md ile birebir aynı olmalı.
    /// </summary>
    public static class CreditsText
    {
        public const string FontCredit = "Liberation Sans — SIL Open Font License 1.1";

        public static string Build(IEnumerable<AircraftData> aircraft)
        {
            var sb = new StringBuilder();
            var credited = (aircraft ?? Enumerable.Empty<AircraftData>())
                .Where(a => a != null && !string.IsNullOrWhiteSpace(a.modelCredit))
                .OrderBy(a => a.sortOrder)
                .ToList();

            if (credited.Count > 0)
            {
                sb.AppendLine("<b>UÇAK MODELLERİ</b>");
                foreach (var a in credited)
                    sb.Append("<b>").Append(a.displayName).Append(":</b> ").AppendLine(a.modelCredit.Trim());
                sb.AppendLine();
            }

            sb.AppendLine("<b>YAZI TİPİ</b>");
            sb.Append(FontCredit);
            return sb.ToString();
        }
    }
}
