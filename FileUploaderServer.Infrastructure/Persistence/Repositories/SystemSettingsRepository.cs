using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.Persistence;

public sealed class SystemSettingsRepository(AppDbContext db) : ISystemSettingsRepository
{
    public Task<SystemSettings> ReadAsync(CancellationToken ct) => db.SystemSettings.SingleAsync(value => value.Id == 1, ct);
}
