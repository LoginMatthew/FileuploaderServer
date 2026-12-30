using System.Security.Claims;
using FileUploaderServer.Application.Contracts;

namespace FileUploaderServer.Controllers;

internal static class RequestActor
{
    internal static Actor? Optional(ClaimsPrincipal principal) => long.TryParse(principal.FindFirstValue("sub"), out var id)
        ? new Actor(id, principal.Identity?.Name ?? "", principal.FindFirstValue("role") ?? "Guest", principal.FindFirstValue("sid")) : null;
    internal static Actor Required(ClaimsPrincipal principal) => Optional(principal) ?? throw new ApplicationProblem(401);
}
