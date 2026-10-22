using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jolisoft.Demo.WebAPI.Controllers;

public sealed record EvaluateIdentityFixtureRequest(string Scenario);

[ApiController]
[Route("api/identity-fixtures")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class IdentityFixturesController(FixturePolicyDemo demo) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<IdentityFixture>> List() => Ok(FixturePolicyDemo.Fixtures);

    [HttpPost("evaluate")]
    public async Task<IActionResult> Evaluate(EvaluateIdentityFixtureRequest request)
    {
        var result = await demo.EvaluateAsync(request.Scenario);
        // Use explicit JSON status results, not Challenge/Forbid sign-in handlers.
        // This endpoint demonstrates outcomes without authenticating its caller.
        return result == null ? NotFound(new { error = "Unknown local identity fixture." }) : StatusCode(result.StatusCode, result);
    }
}
