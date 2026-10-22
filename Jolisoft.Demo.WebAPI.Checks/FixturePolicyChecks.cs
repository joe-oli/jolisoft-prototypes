using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Jolisoft.Demo.WebAPI.Controllers;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

internal static class FixturePolicyChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore(FixturePolicy.Configure);
        services.AddSingleton<ClaimProfileNormalizer>();
        services.AddSingleton<IOrganisationDirectory, FixtureOrganisationDirectory>();
        services.AddSingleton<ClaimProfileResolver>();
        services.AddTransient<FixturePolicyDemo>();
        using var provider = services.BuildServiceProvider();
        var demo = provider.GetRequiredService<FixturePolicyDemo>();
        var authorization = provider.GetRequiredService<IAuthorizationService>();
        foreach (var fixture in FixturePolicyDemo.Fixtures)
        {
            var result = (await demo.EvaluateAsync(fixture.Id))!;
            check(result.StatusCode == fixture.ExpectedStatus && result.Mode == "Local fixture simulation",
                $"Fixture {fixture.Id} produces expected {fixture.ExpectedStatus}");
        }
        var editor = (await demo.EvaluateAsync("editor"))!;
        var viewer = (await demo.EvaluateAsync("viewer"))!;
        check(editor.PolicyEvaluated && editor.Profile != null && viewer.PolicyEvaluated && viewer.Profile != null,
            "Allowed and forbidden cases both have resolved profiles and evaluated policies");
        check(editor.Policy == FixturePolicy.Name && editor.PolicyClaims.Any(claim => claim.Type == FixturePolicy.PermissionClaim && claim.Value == "edit") &&
            !viewer.PolicyClaims.Any(claim => claim.Type == FixturePolicy.PermissionClaim),
            "Results expose the named policy and actual fixed permission difference for review");
        var invalid = (await demo.EvaluateAsync("malformed-business"))!;
        check(!invalid.PolicyEvaluated && invalid.Profile == null && invalid.ErrorCode == "invalid_business_json",
            "Invalid input is separated from a forbidden resolved profile");
        check((await demo.EvaluateAsync("missing-given-name"))!.Profile!.Profile.DisplayName == "Example",
            "Missing given name still allows the fixed editor policy");
        check(await demo.EvaluateAsync("unrecognised") == null, "Unknown fixture is not silently mapped to a privileged identity");
        var profile = editor.Profile!;
        ClaimsPrincipal Principal(bool authenticated, string permission = "edit", string person = "ACME-PERSON-001", string organisation = "ACME-LOCAL-001") =>
            new(new ClaimsIdentity(new Claim[] { new(ClaimTypes.NameIdentifier, person), new(FixturePolicy.PermissionClaim, permission), new(FixturePolicy.OrganisationClaim, organisation) },
                authenticated ? FixturePolicy.AuthenticationType : null));
        check((await authorization.AuthorizeAsync(Principal(true), profile, FixturePolicy.Name)).Succeeded, "Real ASP.NET policy accepts the matching fixed editor identity");
        check(!(await authorization.AuthorizeAsync(Principal(false), profile, FixturePolicy.Name)).Succeeded,
            "Permission claim on an anonymous identity cannot satisfy authenticated-user requirement");
        check(!(await authorization.AuthorizeAsync(Principal(true, permission: "read"), profile, FixturePolicy.Name)).Succeeded,
            "Read-only permission does not satisfy edit policy");
        check(!(await authorization.AuthorizeAsync(Principal(true, person: "ACME-PERSON-OTHER"), profile, FixturePolicy.Name)).Succeeded,
            "Policy rejects a different person from resolved profile");
        check(!(await authorization.AuthorizeAsync(Principal(true, organisation: "ACME-LOCAL-OTHER"), profile, FixturePolicy.Name)).Succeeded,
            "Policy rejects a different organisation from resolved resource");
        check(!(await authorization.AuthorizeAsync(Principal(true), profile with { Organisation = profile.Organisation with { Active = false } }, FixturePolicy.Name)).Succeeded,
            "Inactive resource cannot satisfy the policy even with edit permission");
        var caller = new ClaimsPrincipal(new ClaimsIdentity([new Claim("caller", "unchanged")]));
        var context = new DefaultHttpContext { User = caller };
        var controller = new IdentityFixturesController(demo) { ControllerContext = new ControllerContext { HttpContext = context } };
        check(await controller.Evaluate(new("anonymous")) is ObjectResult { StatusCode: 401 } &&
            await controller.Evaluate(new("viewer")) is ObjectResult { StatusCode: 403 } &&
            await controller.Evaluate(new("editor")) is ObjectResult { StatusCode: 200 }, "Controller returns explicit JSON 401/403/200 results");
        check(ReferenceEquals(context.User, caller) && !context.User.Identity!.IsAuthenticated && !context.Response.Headers.ContainsKey("Set-Cookie"),
            "Evaluating fixtures does not sign in the caller or issue a cookie");
        check(await controller.Evaluate(new("unknown")) is NotFoundObjectResult, "Controller returns 404 for unknown fixture");
    }

    public static async Task RunHttpAsync(HttpClient client, Action<bool, string> check)
    {
        var fixtures = await client.GetFromJsonAsync<IdentityFixture[]>("api/identity-fixtures");
        check(fixtures?.Length == 7, "HTTP exposes seven reviewable local scenarios");
        foreach (var fixture in fixtures!)
        {
            using var response = await client.PostAsJsonAsync("api/identity-fixtures/evaluate", new { scenario = fixture.Id });
            var body = (await response.Content.ReadFromJsonAsync<FixturePolicyResult>())!;
            check((int)response.StatusCode == fixture.ExpectedStatus && body.StatusCode == fixture.ExpectedStatus &&
                body.Scenario == fixture.Id && response.Headers.Location == null && !response.Headers.Contains("Set-Cookie"),
                $"HTTP {fixture.Id}: actual {fixture.ExpectedStatus}, JSON result, no sign-in cookie or redirect");
        }
        using var spoof = await client.PostAsJsonAsync("api/identity-fixtures/evaluate", new { scenario = "viewer", role = "Administrator", permission = "edit" });
        check(spoof.StatusCode == HttpStatusCode.Forbidden, "Submitted role/permission fields cannot upgrade the fixed viewer fixture");
        using var unknown = await client.PostAsJsonAsync("api/identity-fixtures/evaluate", new { scenario = "unknown" });
        check(unknown.StatusCode == HttpStatusCode.NotFound, "HTTP unknown fixture returns 404");
        using var missing = await client.PostAsJsonAsync("api/identity-fixtures/evaluate", new { });
        check(missing.StatusCode == HttpStatusCode.BadRequest, "HTTP missing fixture identifier returns 400");
        using var workflow = await client.GetAsync("api/workflows");
        using var documents = await client.GetAsync("api/documents");
        using var sample = await client.GetAsync("api/serialization/xml/sample");
        check(workflow.IsSuccessStatusCode && documents.IsSuccessStatusCode && sample.IsSuccessStatusCode,
            "Existing workflow/document/XML routes still allow their ordinary anonymous local access");
    }
}
