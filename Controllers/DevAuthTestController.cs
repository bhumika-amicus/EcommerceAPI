using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web.Resource;

namespace EcommerceAPI.Controllers;

/// <summary>
/// Temporary Development-only controller to verify Entra ID authentication,
/// access_as_user scope, and Admin role without hitting the unavailable SQL database.
/// </summary>
[ApiController]
[ApiVersionNeutral]
[Route("api/dev/auth-test")]
[Authorize]
[RequiredScope("access_as_user")]
public class DevAuthTestController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;

    public DevAuthTestController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet("scope")]
    public IActionResult TestScope()
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        var scopes = User.FindAll("scp")
            .Concat(User.FindAll("http://schemas.microsoft.com/identity/claims/scope"))
            .Select(c => c.Value)
            .Distinct();

        var roles = User.FindAll(ClaimTypes.Role)
            .Concat(User.FindAll("roles"))
            .Select(c => c.Value)
            .Distinct();

        return Ok(new
        {
            success = true,
            message = "Authenticated with valid Entra ID token and access_as_user scope.",
            user = User.Identity?.Name ?? User.FindFirst("preferred_username")?.Value,
            audience = User.FindFirst("aud")?.Value,
            scopes,
            roles
        });
    }

    [HttpDelete("admin")]
    [Authorize("Admin")]
    public IActionResult TestAdminRole()
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        return Ok(new
        {
            success = true,
            message = "Authenticated with access_as_user scope AND Admin role.",
            user = User.Identity?.Name ?? User.FindFirst("preferred_username")?.Value
        });
    }
}
