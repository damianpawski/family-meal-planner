using System.Globalization;
using System.Text;

namespace MealPlanner.Contracts;

/// <summary>
/// What SEC-03 does to every text a request carries. The server applies it as a request is
/// read, so no handler can forget it, and the app can show the same length the server counts.
/// Passwords and invite tokens are exempt: they are used as sent, apart from a password's Unicode form.
/// </summary>
public static class TextRules
{
    /// <summary>
    /// The text without its invisible characters, in Unicode normal form C and trimmed.
    /// The characters go first, so "e", a zero-width space and an accent still compose to one
    /// letter. Line breaks go with them: only steps and descriptions keep them, and they
    /// will say so when they arrive.
    /// </summary>
    public static string Clean(string text)
    {
        var visible = new StringBuilder(text.Length);
        // An unpaired surrogate comes out as U+FFFD, so what follows can't fail on it.
        foreach (var rune in text.EnumerateRunes())
        {
            if (!IsInvisible(rune))
            {
                visible.Append(rune);
            }
        }

        return visible.ToString().Normalize(NormalizationForm.FormC).Trim();
    }

    /// <summary>The length a person sees: an emoji, or a letter with its accents, is one.</summary>
    public static int Length(string text) => new StringInfo(text).LengthInTextElements;

    // Control characters and line and paragraph separators, which no name has a use for, and
    // the formatting characters that hide in a text or change how it reads: the direction
    // overrides, embeddings and isolates (a name that shows backwards), the zero-width space,
    // the word joiner and the byte order mark. The zero-width joiner and the direction marks
    // stay, because emoji such as a family, and several scripts, can't be written without them.
    private static bool IsInvisible(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator
        || rune.Value is (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069) or 0x200B or 0x2060 or 0xFEFF;
}
