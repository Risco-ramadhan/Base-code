using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.ClientCustomizations.MaterioHq;

/// <summary>
/// Example client-specific API Controller under WebAPI/ClientCustomizations/{ClientCode}/.
/// Guarded by [RequiresClientCode("MATERIO-HQ")] so it returns 404 on other client deployments.
/// </summary>
[ApiController]
[Route("api/v1/client/materio-hq")]
[RequiresClientCode("MATERIO-HQ")]
[Authorize]
public sealed class MaterioHqCustomController(IClientContext clientContext) : ControllerBase
{
    [HttpGet("summary")]
    public ActionResult<ApiResponse<object>> GetCustomSummary()
    {
        return Ok(ApiResponse<object>.Ok(new
        {
            ClientCode = clientContext.ClientCode,
            ExtensionPath = "src/Backend/EnterpriseBase.WebAPI/ClientCustomizations/MaterioHq/MaterioHqCustomController.cs",
            Message = "Client-specific endpoint active exclusively for MATERIO-HQ."
        }));
    }
}
