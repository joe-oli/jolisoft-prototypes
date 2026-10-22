using System.Text.Json;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jolisoft.Demo.WebAPI.Controllers;

[ApiController]
[Route("api/diagnostics")]
public sealed class DiagnosticsController(LocalHttpDiagnostics diagnostics) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<HttpDiagnosticEntry>> List() => Ok(diagnostics.Snapshot());

    [HttpDelete]
    public IActionResult Clear()
    {
        diagnostics.Clear();
        return NoContent();
    }

    // Fictional JSON-only capture target. Echoes the complete parsed value, not a preview.
    [HttpPost("echo")]
    [Consumes("application/json")]
    public ActionResult<JsonElement> Echo([FromBody] JsonElement payload) => Ok(payload);
}
