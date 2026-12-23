using System.Text;

namespace SubnetZero.Core;

/// <summary>Cleans names that come from other machines before they reach menus or logs.</summary>
public static class TextRules
{
    public const int MaxPlayerNameLength = 24;
    public const int MaxServerNameLength = 32;

    public static string Clean(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        var builder = new StringBuilder(maxLength);
        foreach (Rune rune in text.EnumerateRunes())
        {
            // Control and format characters could break menus or reverse the text direction.
            var category = Rune.GetUnicodeCategory(rune);
            if (category is System.Globalization.UnicodeCategory.Control
                or System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator
                or System.Globalization.UnicodeCategory.ParagraphSeparator)
            {
                continue;
            }

            if (builder.Length + rune.Utf16SequenceLength > maxLength)
            {
                break;
            }

            builder.Append(rune.ToString());
        }

        return builder.ToString().Trim();
    }
}
