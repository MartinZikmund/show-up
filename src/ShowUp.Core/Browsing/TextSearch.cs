using System.Globalization;
using System.Text;

namespace ShowUp.Core.Browsing;

/// <summary>Word search that ignores case, diacritics, punctuation and word order. Both sides go through <see cref="Normalize"/>.</summary>
public static class TextSearch
{
    /// <summary>Lowercase words without diacritics, separated by single spaces: "Insanity MAX:30" is "insanity max 30".</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        StringBuilder builder = new(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>True when every word of the query is somewhere in the text, also written together ("max30", "hiphop").</summary>
    public static bool Matches(string text, string query)
    {
        var joined = text.Replace(" ", "", StringComparison.Ordinal);
        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => joined.Contains(word, StringComparison.Ordinal));
    }
}
