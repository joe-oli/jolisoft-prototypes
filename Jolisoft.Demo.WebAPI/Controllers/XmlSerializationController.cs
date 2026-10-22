using Jolisoft.Demo.WebAPI.Models;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace Jolisoft.Demo.WebAPI.Controllers;

public sealed record DeserializeXmlRequest(string Xml);

[ApiController]
[Route("api/serialization/xml")]
public sealed class XmlSerializationController(XmlSerializationWorkbench workbench) : ControllerBase
{
    [HttpGet("sample")]
    public ActionResult<XmlExchange> Sample() => Ok(XmlSerializationWorkbench.Sample());

    [HttpPost("roundtrip")]
    [RequestSizeLimit(131072)]
    public ActionResult<XmlRoundTripResult> RoundTrip(XmlExchange payload)
    {
        try { return Ok(workbench.RoundTrip(payload)); }
        catch (ArgumentException error) { return BadRequest(new { error = error.Message }); }
    }

    [HttpPost("deserialize")]
    [RequestSizeLimit(524288)]
    public ActionResult<XmlRoundTripResult> Deserialize(DeserializeXmlRequest request)
    {
        try { return Ok(workbench.RoundTrip(workbench.Deserialize(request.Xml))); }
        catch (ArgumentException error) { return BadRequest(new { error = error.Message }); }
    }
}
