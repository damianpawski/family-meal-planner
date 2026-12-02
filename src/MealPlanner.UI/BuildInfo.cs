using System.Globalization;
using System.Reflection;

namespace MealPlanner.UI;

/// <summary>
/// Which build this is, for About (UPD-06): the version and the date of its commit, both from
/// git at build time (D4), never from the clock of the machine the app runs on.
/// </summary>
/// <param name="Version">Such as 1.4.2, or 0.0.0-alpha.0.5 before the first tag.</param>
/// <param name="CommitDate">When the commit was made, in the time zone it was made in.</param>
/// <param name="BuildStamp">Only on a local build: the time it was built, such as 14:32:05.</param>
public sealed record BuildInfo(string Version, DateTimeOffset? CommitDate, string? BuildStamp = null)
{
    /// <summary>"Version 1.4.2 · 12 Oct 2026", with " · build 14:32:05" after it on a local build.</summary>
    public string Line
    {
        get
        {
            var line = $"Version {Version}";
            if (CommitDate is { } date)
            {
                // The invariant culture, so the month is always three letters: en-GB says
                // "Sept" for September.
                line += $" · {date.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
            }

            return BuildStamp is null ? line : $"{line} · build {BuildStamp}";
        }
    }

    public static BuildInfo FromAssembly(Assembly assembly)
    {
        // The SDK can append +<commit hash> to the version; About shows the version alone.
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(attribute => attribute.Key, attribute => attribute.Value);
        return new BuildInfo(
            informational.Split('+')[0],
            metadata.TryGetValue("CommitDate", out var date) && DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture, out var parsed) ? parsed : null,
            metadata.GetValueOrDefault("BuildStamp"));
    }
}
