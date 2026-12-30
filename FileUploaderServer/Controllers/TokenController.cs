using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Services;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace FileUploaderServer.Controllers;

[ApiController, Route("api/[controller]")]
public sealed class TokenController(SessionService sessions, IHostEnvironment environment) : ControllerBase
{
    [HttpPost("refresh")]
    public async Task<ActionResult<SessionResponse>> Refresh([FromBody] SessionRequest request, CancellationToken ct)
    {
        var session = await sessions.RefreshAsync(ReadCredential(), ct);
        TokenService.WriteSessionCookie(Response, IsSecure, session);

        return Ok(session.Response);
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke([FromBody] SessionRequest request, CancellationToken ct)
    {
        await sessions.RevokeAsync(ReadCredential(), ct);
        TokenService.ClearSessionCookie(Response, IsSecure);

        return NoContent();
    }

    private SessionCredential? ReadCredential() => TokenService.TryReadSessionCookie(Request, out var id, out var token)
        ? new SessionCredential(id, token) : null;
    private bool IsSecure => Request.IsHttps || !environment.IsDevelopment();
}
