using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class TokenController(AppDbContext db, TokenService tokens, IHostEnvironment environment, AuditLog audit) : ControllerBase
{
    [HttpPost("refresh")]
    public async Task<ActionResult<SessionResponse>> Refresh([FromBody] SessionRequest request, CancellationToken cancellationToken)
    {
        var user = await FindSessionAsync(cancellationToken);

        if (user is null)
            return Unauthorized();

        var session = tokens.RefreshSession(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Unauthorized();
        }

        TokenService.WriteSessionCookie(Response, IsSecure, session);

        return Ok(session.Response);
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke([FromBody] SessionRequest request, CancellationToken cancellationToken)
    {
        var user = await FindSessionAsync(cancellationToken);

        if (user is not null)
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            audit.Add(user.Id, user.UserName, "session.logout");
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict();
            }
        }

        TokenService.ClearSessionCookie(Response, IsSecure);
        return NoContent();
    }

    private async Task<UserModel?> FindSessionAsync(CancellationToken cancellationToken)
    {
        if (!TokenService.TryReadSessionCookie(Request, out var userId, out var token))
            return null;

        var user = await db.Users.FindAsync([userId], cancellationToken);

        return user is { IsApproved: true } && tokens.IsActive(user, token) ? user : null;
    }

    private bool IsSecure => Request.IsHttps || !environment.IsDevelopment();
}
