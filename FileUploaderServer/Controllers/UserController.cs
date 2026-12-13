using System.Security.Claims;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace FileUploaderServer.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class UserController(AppDbContext db, TokenService tokens, IHostEnvironment environment) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("account")]
    [HttpPost("login")]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var username = request.UserName.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(account => account.UserName.ToLower() == username, cancellationToken);
        if (user is null || !HashingPassword.Verify(request.Password, user.Password, user.Salt))
            return Unauthorized(new ProblemDetails { Title = "Invalid username or password." });

        var session = tokens.StartSession(user);
        await db.SaveChangesAsync(cancellationToken);
        TokenService.WriteSessionCookie(Response, IsSecure, session);
        return Ok(session.Response);
    }

    [AllowAnonymous]
    [EnableRateLimiting("account")]
    [HttpPost("registration")]
    public async Task<IActionResult> Register(RegistrationRequest request, CancellationToken cancellationToken)
    {
        var username = request.UserName.Trim();
        if (username.Length == 0)
            return BadRequest(new ProblemDetails { Title = "Username is required." });

        var role = request.Role ?? AccountRoles.Guest;
        if (!AccountRoles.IsValid(role))
            return BadRequest(new ProblemDetails { Title = "Unknown role." });

        if (role != AccountRoles.Guest && !User.IsInRole(AccountRoles.Administrator))
            return Forbid();

        var normalized = username.ToLowerInvariant();
        if (await db.Users.AnyAsync(user => user.UserName.ToLower() == normalized, cancellationToken))
            return Conflict(new ProblemDetails { Title = "This username already exists." });

        var hash = HashingPassword.Hash(request.Password, out var salt);
        var user = new UserModel { UserName = username, Password = hash, Salt = salt, Roles = role };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            return Conflict(new ProblemDetails { Title = "This username already exists." });
        }

        return StatusCode(StatusCodes.Status201Created, ToResponse(user));
    }

    [HttpGet]
    public async Task<ActionResult<PageResult<UserResponse>>> GetUsers([FromQuery] PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Users.AsNoTracking();
        if (!User.IsInRole(AccountRoles.Administrator))
            query = User.IsInRole(AccountRoles.User)
                ? query.Where(user => user.Roles == null || !user.Roles.Contains(AccountRoles.Administrator))
                : query.Where(user => user.Id == CurrentUserId);

        if (!string.IsNullOrWhiteSpace(page.FilterNameSearch))
        {
            var search = page.FilterNameSearch.Trim().ToLowerInvariant();
            query = query.Where(user => user.UserName.ToLower().Contains(search));
        }

        var filter = page.SelectedType?.Trim();
        if (string.Equals(filter, "All (Guest + User + Admin)", StringComparison.OrdinalIgnoreCase))
            filter = "All";

        if (AccountRoles.IsValid(filter ?? ""))
        {
            query = filter == AccountRoles.User
                ? query.Where(user => user.Roles != null && user.Roles.Contains(AccountRoles.User)
                    && !user.Roles.Contains(AccountRoles.Administrator))
                : query.Where(user => user.Roles != null && user.Roles.Contains(filter!));
        }

        var ordered = page.IsDescendingOrder ? query.OrderByDescending(user => user.UserName) : query.OrderBy(user => user.UserName);
        var count = await query.CountAsync(cancellationToken);
        var users = await ordered.ThenBy(user => user.Id).Skip(page.Page * page.PageSize)
            .Take(page.PageSize).ToListAsync(cancellationToken);
        return new PageResult<UserResponse>(
            new PageSummary(count, (int)Math.Ceiling((double)count / page.PageSize), page.Page),
            users.Select(ToResponse).ToArray());
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FindAsync([id], cancellationToken);
        if (user is null)
            return NotFound();

        var currentRole = AccountRoles.Normalize(user.Roles);

        if (request.Role is { } role && role != currentRole)
        {
            if (!AccountRoles.IsValid(role))
                return BadRequest(new ProblemDetails { Title = "Unknown role." });

            if (id == CurrentUserId)
                return Forbid();

            user.Roles = role;
        }

        if (request.NewPassword is { } password)
        {
            user.Password = HashingPassword.Hash(password, out var salt);
            user.Salt = salt;
        }

        if (request.NewPassword is not null || (request.Role is not null && request.Role != currentRole))
        {
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        if (id == CurrentUserId)
            return BadRequest(new ProblemDetails { Title = "You cannot delete your own account." });

        var user = await db.Users.FindAsync([id], cancellationToken);
        if (user is null)
            return NotFound();

        db.Users.Remove(user);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private long CurrentUserId => long.Parse(User.FindFirstValue("sub")!, System.Globalization.CultureInfo.InvariantCulture);
    private bool IsSecure => Request.IsHttps || !environment.IsDevelopment();

    private static UserResponse ToResponse(UserModel user) =>
        new(user.Id, user.UserName, AccountRoles.Normalize(user.Roles));
}
