using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;

namespace Jolisoft.Demo.WebAPI.Services;

public sealed record IdentityFixture(string Id, string Title, int ExpectedStatus);
public sealed record FixtureClaim(string Type, string Value);
public sealed record FixturePolicyResult(string Scenario, string Mode, int StatusCode, string Outcome,
    string Stage, bool PolicyEvaluated, string Policy, ResolvedAcmeProfile? Profile, IReadOnlyList<FixtureClaim> Claims,
    IReadOnlyList<FixtureClaim> PolicyClaims,
    string? ErrorCode, string Explanation);

public static class FixturePolicy
{
    public const string Name = "AcmeFixtureEdit";
    public const string PermissionClaim = "acme:fixture:permission";
    public const string OrganisationClaim = "acme:fixture:organisation";
    public const string AuthenticationType = "ACME-LOCAL-FIXTURE";

    public static void Configure(AuthorizationOptions options) => options.AddPolicy(Name, policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim(PermissionClaim, "edit")
        .RequireAssertion(context => context.Resource is ResolvedAcmeProfile profile &&
            profile.Organisation.Active &&
            context.User.HasClaim(ClaimTypes.NameIdentifier, profile.Profile.PersonId) &&
            context.User.HasClaim(OrganisationClaim, profile.Organisation.Registration)));
}

// Principals exist only as arguments to IAuthorizationService. Never changes
// HttpContext.User or signs in the caller; all permissions come from fixed fixtures.
public sealed class FixturePolicyDemo(ClaimProfileResolver profiles, IAuthorizationService authorization)
{
    public static IReadOnlyList<IdentityFixture> Fixtures => new IdentityFixture[]
    {
        new("anonymous", "Anonymous", 401),
        new("editor", "Active organisation editor", 200),
        new("viewer", "Active organisation viewer", 403),
        new("missing-given-name", "Editor without a given name", 200),
        new("malformed-business", "Malformed business claim", 400),
        new("missing-organisation", "Organisation not found", 400),
        new("inactive-organisation", "Inactive organisation", 400)
    };

    public async Task<FixturePolicyResult?> EvaluateAsync(string scenario)
    {
        if (!Fixtures.Any(fixture => fixture.Id == scenario)) return null;
        var anonymous = scenario == "anonymous";
        var claims = anonymous ? [] : BuildClaims(scenario);
        var visibleClaims = claims.Select(claim => new FixtureClaim(claim.Type, claim.Value)).ToArray();
        ResolvedAcmeProfile? profile = null;
        if (!anonymous)
        {
            try { profile = profiles.Resolve(claims); }
            catch (ClaimProfileException error)
            {
                return new(scenario, "Local fixture simulation", 400, "Invalid profile", "Profile resolution", false,
                    FixturePolicy.Name, null, visibleClaims, [], error.Code, error.Message);
            }
        }
        var principal = new ClaimsPrincipal(new ClaimsIdentity());
        if (profile != null)
        {
            var identityClaims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, profile.Profile.PersonId),
                new(ClaimTypes.Name, profile.Profile.DisplayName),
                new(FixturePolicy.OrganisationClaim, profile.Organisation.Registration)
            };
            if (scenario is "editor" or "missing-given-name") identityClaims.Add(new(FixturePolicy.PermissionClaim, "edit"));
            principal = new(new ClaimsIdentity(identityClaims, FixturePolicy.AuthenticationType));
        }
        var decision = await authorization.AuthorizeAsync(principal, profile, FixturePolicy.Name);
        var status = decision.Succeeded ? 200 : anonymous ? 401 : 403;
        return new(scenario, "Local fixture simulation", status,
            status == 200 ? "Allowed" : status == 401 ? "Anonymous" : "Forbidden", "Authorization", true,
            FixturePolicy.Name, profile, visibleClaims, principal.Claims.Select(claim => new FixtureClaim(claim.Type, claim.Value)).ToArray(), null, status switch
            {
                200 => "The fixed local editor identity satisfies the edit policy for this resolved organisation.",
                401 => "No fixture identity was supplied. The authenticated-user requirement failed.",
                _ => "The local profile resolved, but this fixture has no edit permission."
            });
    }

    private static Claim[] BuildClaims(string scenario)
    {
        var registration = scenario switch
        {
            "missing-organisation" => "ACME-LOCAL-999", "inactive-organisation" => "ACME-LOCAL-002", _ => "ACME-LOCAL-001"
        };
        var business = scenario == "malformed-business" ? "{" : JsonSerializer.Serialize(new
        {
            subjectId = registration, email = "riley@example.test",
            attributes = new[] { new { name = "person_id", value = "ACME-PERSON-001" } }
        });
        var claims = new List<Claim> { new("family_name", "Example"), new(ClaimProfileNormalizer.BusinessClaim, business) };
        if (scenario != "missing-given-name") claims.Add(new("given_name", "Riley"));
        return claims.ToArray();
    }
}
