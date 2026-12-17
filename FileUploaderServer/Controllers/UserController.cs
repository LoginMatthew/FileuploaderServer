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
public sealed class UserController(AppDbContext db, TokenService tokens, IHostEnvironment environment, AuditLog audit, TimeProvider clock) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("account")]
    [HttpPost("login")]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var username = request.UserName.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(account => account.UserName.ToLower() == username, cancellationToken);

        if (user is null || !HashingPassword.Verify(request.Password, user.Password, user.Salt))
            return ApiProblem.Create(401, "errorInvalidCredentials", "Invalid username or password.");

        if (!user.IsApproved)
            return ApiProblem.Create(403, "errorApprovalRequired", "An administrator must approve your account before you can sign in.");

        var session = tokens.StartSession(user);
        audit.Add(user.Id, user.UserName, "session.login");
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
            return ApiProblem.Create(400, "errorUsernameRequired", "Username is required.");

        var role = request.Role ?? AccountRoles.Guest;

        if (!AccountRoles.IsValid(role))
            return ApiProblem.Create(400, "errorRole", "Unknown role.");

        if (role != AccountRoles.Guest && !User.IsInRole(AccountRoles.Administrator))
            return Forbid();

        var normalized = username.ToLowerInvariant();

        if (await db.Users.IgnoreQueryFilters().AnyAsync(user => user.UserName.ToLower() == normalized, cancellationToken))
            return ApiProblem.Create(409, "errorUsernameTaken", "This username is already registered.");

        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.IgnoreQueryFilters().AnyAsync(user => user.Email == email, cancellationToken))
            return ApiProblem.Create(409, "errorEmailTaken", "This email address is already registered.");

        var hash = HashingPassword.Hash(request.Password, out var salt);
        var isAdmin = User.IsInRole(AccountRoles.Administrator);
        var user = new UserModel
        {
            UserName = username,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            Email = email,
            Password = hash,
            Salt = salt,
            Roles = role,
            IsApproved = isAdmin
        };
        audit.Add(User, "account.registered", username);
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            return ApiProblem.Create(409, "errorUsernameTaken", "This username is already registered.");
        }

        return StatusCode(StatusCodes.Status201Created, ToResponse(user, true));
    }

    [HttpGet]
    public async Task<ActionResult<PageResult<UserResponse>>> GetUsers([FromQuery] PageRequest pageRequest, CancellationToken cancellationToken)
    {
        var isAdmin = User.IsInRole(AccountRoles.Administrator);

        if (pageRequest.DeletedOnly && !isAdmin)
            return Forbid();

        var query = pageRequest.DeletedOnly
            ? db.Users.IgnoreQueryFilters().AsNoTracking().Where(user => user.DeletedAt != null)
            : db.Users.AsNoTracking();
        var accountId = CurrentUserId;

        if (!isAdmin)
        {
            query = User.IsInRole(AccountRoles.User)
                ? query.Where(user => user.IsApproved && (user.Id == accountId || user.Roles == null || !user.Roles.Contains(AccountRoles.Administrator)))
                : query.Where(user => user.Id == accountId);
        }

        if (PageQueries.SearchTerm(pageRequest) is { } search)
        {
            query = query.Where(user => user.UserName.ToLower().Contains(search)
                || (user.DisplayName != null && user.DisplayName.ToLower().Contains(search)));
        }

        var filter = pageRequest.SelectedType?.Trim();

        if (string.Equals(filter, "All (Guest + User + Admin)", StringComparison.OrdinalIgnoreCase))
            filter = "All";

        if (isAdmin && string.Equals(filter, "Pending", StringComparison.OrdinalIgnoreCase))
            query = query.Where(user => !user.IsApproved);
        else if (isAdmin && AccountRoles.IsValid(filter ?? ""))
        {
            query = filter == AccountRoles.User
                ? query.Where(user => user.Roles != null && user.Roles.Contains(AccountRoles.User)
                    && !user.Roles.Contains(AccountRoles.Administrator))
                : query.Where(user => user.Roles != null && user.Roles.Contains(filter!));
        }

        var ordered = UserListQuery.Sort(query, pageRequest, isAdmin);

        return await PageQueries.ReadAsync(query, ordered, pageRequest,
            user => ToResponse(user, isAdmin || user.Id == accountId), cancellationToken);
    }

    [HttpGet("me")]
    public async Task<ActionResult<ProfileResponse>> Profile(CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(account => account.Id == CurrentUserId, cancellationToken);

        return new ProfileResponse(user.Id, user.UserName, AccountRoles.Normalize(user.Roles),
            user.Email, user.DisplayName, user.BirthName, user.Language, user.Theme);
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(account => account.Id == CurrentUserId, cancellationToken);
        user.DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
        user.BirthName = string.IsNullOrWhiteSpace(request.BirthName) ? null : request.BirthName.Trim();
        user.Language = request.Language;
        user.Theme = request.Theme;
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "account.profile.updated", user.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPost("{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, CancellationToken cancellationToken)
    {
        var user = await db.Users.FindAsync([id], cancellationToken);

        if (user is null)
            return NotFound();

        if (!user.IsApproved)
        {
            user.IsApproved = true;
            user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            audit.Add(User, "account.approved", id.ToString());
            await db.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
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
                return ApiProblem.Create(400, "errorRole", "Unknown role.");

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

        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "account.updated", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        if (id == CurrentUserId)
            return ApiProblem.Create(400, "errorOwnAccount", "You cannot delete your own account.");

        var user = await db.Users.FindAsync([id], cancellationToken);

        if (user is null)
            return NotFound();

        user.DeletedAt = user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        audit.Add(User, "account.deleted", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPost("{id:long}/restore")]
    public async Task<IActionResult> Restore(long id, CancellationToken cancellationToken)
    {
        var user = await db.Users.IgnoreQueryFilters()
            .SingleOrDefaultAsync(account => account.Id == id && account.DeletedAt != null, cancellationToken);

        if (user is null)
            return NotFound();

        user.DeletedAt = null;
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "account.restored", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private long CurrentUserId => long.Parse(User.FindFirstValue("sub")!, System.Globalization.CultureInfo.InvariantCulture);
    private bool IsSecure => Request.IsHttps || !environment.IsDevelopment();

    private static UserResponse ToResponse(UserModel user, bool showAccountDetails) =>
        new(user.Id, user.UserName, showAccountDetails ? AccountRoles.Normalize(user.Roles) : null,
            user.DisplayName, showAccountDetails ? user.IsApproved : null,
            showAccountDetails ? user.CreatedAt : null, showAccountDetails ? user.UpdatedAt : null,
            showAccountDetails ? user.DeletedAt : null);
}
