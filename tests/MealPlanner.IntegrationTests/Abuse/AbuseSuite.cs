using System.Net;

namespace MealPlanner.IntegrationTests.Abuse;

/// <summary>What a run of the suite sent, and what went wrong.</summary>
internal sealed record AbuseRun(IReadOnlyList<string> Failures, HashSet<string> KindsSent);

/// <summary>
/// Sends the hostile requests of SEC-10 to the endpoints and checks the answers: nothing is a
/// server error, a refusal says so as ProblemDetails or with nothing at all, and no answer
/// shows an exception or a stack (SEC-09).
/// </summary>
internal static class AbuseSuite
{
    // clientFor gives the client to send a case with. It is asked before every case, because a
    // case can end the session the next one needs.
    public static async Task<AbuseRun> RunAsync(
        Func<AbuseEndpoint, Task<HttpClient>> clientFor, IEnumerable<AbuseEndpoint> endpoints, IReadOnlySet<string> kinds, CancellationToken cancellationToken)
    {
        var failures = new List<string>();
        var sent = new HashSet<string>();

        foreach (var endpoint in endpoints)
        {
            foreach (var abuse in AbuseCases.For(endpoint).Where(abuse => kinds.Contains(abuse.Kind)))
            {
                sent.Add(abuse.Kind);
                if (await JudgeAsync(await clientFor(endpoint), endpoint, abuse, cancellationToken) is { } problem)
                {
                    failures.Add($"{endpoint.Key} · {abuse.Kind} · {abuse.Name}: {problem}");
                }
            }
        }

        return new AbuseRun(failures, sent);
    }

    // Null when the answer is acceptable.
    private static async Task<string?> JudgeAsync(HttpClient client, AbuseEndpoint endpoint, AbuseCase abuse, CancellationToken cancellationToken)
    {
        try
        {
            using var request = abuse.Request();
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (status >= 500)
            {
                return $"answered {status}";
            }

            // A refusal like any other to the checks below, but the case never got to the
            // endpoint, so it proved nothing about it.
            if (endpoint.SignedIn && response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return $"answered {status}, so the case was not sent signed in";
            }

            if (body.Contains("antiforgery token", StringComparison.Ordinal))
            {
                return $"answered {status}, so the case was not sent with a token that is good";
            }

            if (abuse.MustBe is { } expected && response.StatusCode != expected)
            {
                return $"answered {status}, not {(int)expected}";
            }

            if (abuse.MustBeRefused && status is < 400 or >= 500)
            {
                return $"answered {status}, but it had to be refused";
            }

            if (status >= 400)
            {
                var type = response.Content.Headers.ContentType?.MediaType;
                if (body.Length > 0 && type != "application/problem+json")
                {
                    return $"refused with {status} as {type ?? "something with no type"}, not ProblemDetails";
                }

                if (body.Contains("   at ", StringComparison.Ordinal) || body.Contains("Exception", StringComparison.Ordinal))
                {
                    return $"refused with {status}, and the answer shows an exception";
                }
            }

            return null;
        }
        catch (HttpRequestException exception)
        {
            return $"the connection failed ({exception.Message})";
        }
    }
}
