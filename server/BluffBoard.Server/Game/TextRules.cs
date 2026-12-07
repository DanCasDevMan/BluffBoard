using System.Globalization;
using System.Text;

namespace BluffBoard.Server.Game;

public static class TextRules
{
    private static readonly string[] Articles = ["a ", "an ", "the "];

    /// <summary>Lower case, no accents, no punctuation, no leading article: "The Pringles can!" → "pringlescan".</summary>
    public static string Normalize(string text)
    {
        var lower = text.Trim().ToLowerInvariant();
        foreach (var article in Articles)
        {
            if (lower.StartsWith(article, StringComparison.Ordinal))
            {
                lower = lower[article.Length..];
                break;
            }
        }

        var builder = new StringBuilder(lower.Length);
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString();
    }

    /// <summary>True when a lie is the real answer, or contains it ("a pringles can, obviously").</summary>
    public static bool IsTooCloseToTruth(string lie, Prompt prompt)
    {
        var normalizedLie = Normalize(lie);
        foreach (var answer in prompt.AcceptedAnswers)
        {
            var normalizedAnswer = Normalize(answer);
            if (normalizedLie == normalizedAnswer) return true;
            if (normalizedAnswer.Length >= 5 && normalizedLie.Contains(normalizedAnswer, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>Collapses whitespace and trims, so "  big   dog " and "big dog" read the same.</summary>
    public static string Clean(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
