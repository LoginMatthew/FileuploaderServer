using FileUploaderServer.Application.Services;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FileUploaderServer.Controllers;

[ApiController, Authorize, Route("api/[controller]")]
public sealed class UserController(AccountService accounts, SessionService sessions, IHostEnvironment environment) : ControllerBase
{
    [AllowAnonymous, EnableRateLimiting("account"), HttpPost("login")]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var session = await sessions.LoginAsync(request, ct);
        TokenService.WriteSessionCookie(Response, Request.IsHttps || !environment.IsDevelopment(), session);

        return Ok(session.Response);
    }

    [AllowAnonymous, EnableRateLimiting("account"), HttpPost("registration")]
    public async Task<IActionResult> Register(RegistrationRequest request, CancellationToken ct) =>
        StatusCode(201, await accounts.RegisterAsync(request, RequestActor.Optional(User), ct));

    [HttpGet]
    public async Task<ActionResult<PageResult<UserResponse>>> GetUsers([FromQuery] PageRequest request, CancellationToken ct) =>
        await accounts.ListAsync(request, RequestActor.Required(User), ct);

    [HttpGet("me")]
    public async Task<ActionResult<ProfileResponse>> Profile(CancellationToken ct) =>
        await accounts.ProfileAsync(RequestActor.Required(User), ct);

    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request, CancellationToken ct)
    { await accounts.UpdateProfileAsync(request, RequestActor.Required(User), ct); return NoContent(); }

    [Authorize(Roles = AccountRoles.Administrator), HttpPost("{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, CancellationToken ct)
    { await accounts.ApproveAsync(id, RequestActor.Required(User), ct); return NoContent(); }

    [Authorize(Roles = AccountRoles.Administrator), HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, UpdateUserRequest request, CancellationToken ct)
    { await accounts.UpdateAsync(id, request, RequestActor.Required(User), ct); return NoContent(); }

    [Authorize(Roles = AccountRoles.Administrator), HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    { await accounts.DeleteAsync(id, RequestActor.Required(User), ct); return NoContent(); }

    [Authorize(Roles = AccountRoles.Administrator), HttpPost("{id:long}/restore")]
    public async Task<IActionResult> Restore(long id, CancellationToken ct)
    { await accounts.RestoreAsync(id, RequestActor.Required(User), ct); return NoContent(); }
}
