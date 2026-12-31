using System.Globalization;

namespace ShowUp.Core.Localization;

public static class ShortDate
{
    extension(DateOnly date)
    {
        /// <summary>Day and short month the way the language writes them: "Nov 16", "16 Nov", "16. lis".</summary>
        public string ToShortDayMonth()
        {
            var culture = CultureInfo.CurrentCulture;
            return date.ToString(culture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal), culture);
        }
    }
}
