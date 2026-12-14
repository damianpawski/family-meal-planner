using System.Text;
using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;

namespace MealPlanner.IntegrationTests;

internal static class TestAccounts
{
    public const string Password = "Password 1";

    /// <summary>
    /// An account as accepting an invite will make one. It has a password only when given
    /// one, stored as sign-in expects it: in Unicode normal form C (SEC-03).
    /// </summary>
    public static Account New(string email, string? password = null)
    {
        var account = new Account
        {
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            TermsVersion = "test",
            TermsAcceptedAt = DateTimeOffset.UnixEpoch,
        };
        if (password is not null)
        {
            account.PasswordHash = new PasswordHasher<Account>().HashPassword(account, password.Normalize(NormalizationForm.FormC));
        }

        return account;
    }

    /// <summary>A new family with one person in it, who can sign in.</summary>
    public static async Task<Member> CreateMemberAsync(
        this PostgresFixture postgres, string password = Password, bool isOwner = true, string name = "Maria")
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Every test shares one database, and an address belongs to one account.
        var account = New($"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", password);
        var family = new Family { Name = "Rivera", TimeZone = "Europe/Warsaw" };
        var person = new Person { FamilyId = family.Id, AccountId = account.Id, DisplayName = name, IsOwner = isOwner };

        await using var db = postgres.CreateDbContext();
        await db.CreateFamilyAsync(
            family,
            () =>
            {
                db.Add(account);
                db.Add(person);
                return Task.CompletedTask;
            },
            cancellationToken);
        return new Member(account.Email!, password, account.Id, family.Id, person.Id);
    }
}

internal sealed record Member(string Email, string Password, Guid AccountId, Guid FamilyId, Guid PersonId);
