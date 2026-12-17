namespace FileUploaderServer.Models;

public sealed record UserResponse(long Id, string UserName, string? Roles, string? DisplayName, bool? IsApproved,
    DateTime? CreatedAt, DateTime? UpdatedAt, DateTime? DeletedAt);
