using AdoExport.Api.Versioning;

using Microsoft.AspNetCore.Mvc;

namespace AdoExport.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VersionController : ControllerBase
{
    private readonly BuildInfo _buildInfo;

    public VersionController(BuildInfo buildInfo)
    {
        Guard.IsNotNull(buildInfo);

        _buildInfo = buildInfo;
    }

    /// <summary>
    /// The version of this application and the commit it was built from. Nothing else
    /// about the instance is reported.
    /// </summary>
    [HttpGet]
    public ActionResult<BuildInfo> Get()
    {
        // The answer is only useful while it is current. A cache in between would keep
        // reporting the version that was deployed before.
        Response.Headers.CacheControl = "no-store";

        return Ok(_buildInfo);
    }
}