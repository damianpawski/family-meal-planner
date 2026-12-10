using System.Diagnostics.CodeAnalysis;
using MealPlanner.Contracts;
using MimeKit;

namespace MealPlanner.Server.Features.Families.CreateFamily;

/// <summary>What the command was given: a new family's name, time zone and owner (ACC-10).</summary>
internal sealed record CreateFamilyRequest(string Name, string OwnerEmail, string TimeZone)
{
    private const string NameOption = "--name";
    private const string OwnerOption = "--owner";
    private const string TimeZoneOption = "--time-zone";

    /// <summary>
    /// Reads the command line: each of the three options once, each followed by its value,
    /// and nothing else. The texts are cleaned as every request's are (SEC-03).
    /// </summary>
    public static bool TryRead(
        string[] args,
        [NotNullWhen(true)] out CreateFamilyRequest? request,
        [NotNullWhen(false)] out string? problem)
    {
        request = null;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i += 2)
        {
            var option = args[i];
            if (option is not (NameOption or OwnerOption or TimeZoneOption))
            {
                problem = $"Unknown option '{option}'.";
                return false;
            }

            if (i + 1 == args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                problem = $"{option} needs a value.";
                return false;
            }

            if (!values.TryAdd(option, TextRules.Clean(args[i + 1])))
            {
                problem = $"{option} is given twice.";
                return false;
            }
        }

        string[] missing = [.. new[] { NameOption, OwnerOption, TimeZoneOption }.Where(o => !values.ContainsKey(o))];
        if (missing.Length > 0)
        {
            problem = $"Missing: {string.Join(", ", missing)}.";
            return false;
        }

        request = new CreateFamilyRequest(values[NameOption], values[OwnerOption], values[TimeZoneOption]);
        problem = null;
        return true;
    }

    /// <summary>Why the values can't be used, one reason for each; empty when they can.</summary>
    public IEnumerable<string> Problems()
    {
        var nameLength = TextRules.Length(Name);
        if (nameLength is 0 or > Limits.NameCharacters)
        {
            yield return $"{NameOption}: 1 to {Limits.NameCharacters} characters.";
        }

        if (!IsEmailAddress(OwnerEmail))
        {
            yield return $"{OwnerOption}: an email address of up to {Limits.EmailCharacters} characters.";
        }

        if (!IsIanaTimeZone(TimeZone))
        {
            yield return $"{TimeZoneOption}: an IANA time zone id, such as Europe/Warsaw.";
        }
    }

    // The address alone: a mail library would also read "Maria <maria@example.com>", which
    // isn't what an account is made from. Length counts UTF-16 units, never fewer than the
    // characters a person sees, so what passes also fits the column.
    private static bool IsEmailAddress(string text) =>
        text.Length <= Limits.EmailCharacters
        && MailboxAddress.TryParse(text, out var mailbox)
        && mailbox.Address == text
        && text.Contains('@', StringComparison.Ordinal);

    // A Windows name such as "Central Standard Time" resolves too, but isn't an IANA id. A
    // wrongly capitalised id resolves to the right one, so the ids must also be the same.
    private static bool IsIanaTimeZone(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
        && zone.HasIanaId
        && zone.Id == id;
}
