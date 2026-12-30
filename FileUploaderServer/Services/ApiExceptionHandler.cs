using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Context;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using FileUploaderServer.Application.Persistence;

namespace FileUploaderServer.Services;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync( HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ApplicationProblem applicationError)
        {
            context.Response.StatusCode = applicationError.Status;

            if (applicationError.Status == StatusCodes.Status401Unauthorized)
                context.Response.Headers.WWWAuthenticate = "Bearer";

            if (applicationError.Code is not null || applicationError.Title is not null)
                await Results.Problem(statusCode: applicationError.Status, title: applicationError.Title,
                    extensions: new Dictionary<string, object?> { ["code"] = applicationError.Code }).ExecuteAsync(context);

            return true;
        }

        var traceId = context.TraceIdentifier;
        var endpoint = context.GetEndpoint()?.DisplayName;

        if (exception is DbUpdateConcurrencyException or RecordConflictException ||
            context.RequestServices.GetService<IDatabaseErrors>()?.IsConcurrencyConflict(exception) == true)
        {
            logger.LogWarning(exception, "Concurrent change in {Endpoint}. Trace ID {TraceId}.", endpoint, traceId);

            await Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "This item changed. Reload the list and try again.",
                extensions: new Dictionary<string, object?> { ["code"] = "errorRecordChanged", ["traceId"] = traceId })
                .ExecuteAsync(context);

            return true;
        }

        logger.LogError(exception, "Request failed in {Endpoint}. Trace ID {TraceId}.", endpoint, traceId);

        var needsUpgrade = await NeedsDatabaseUpgradeAsync(context, exception, cancellationToken);

        await Results.Problem(
            statusCode: needsUpgrade ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError,
            title: needsUpgrade ? "The database needs an update." : "The server could not complete the request.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = needsUpgrade ? "errorDatabaseUpgrade" : "errorServer",
                ["traceId"] = traceId
            })
            .ExecuteAsync(context);

        return true;
    }

    private async Task<bool> NeedsDatabaseUpgradeAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var classifier = context.RequestServices.GetService<IDatabaseErrors>();

        if (classifier is null)
            return false;

        if (classifier.IsMissingDatabase(exception))
            return true;

        if (!classifier.IsMissingSchema(exception) || context.RequestServices.GetService<AppDbContext>() is not { } db)
            return false;

        try
        {
            return (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any();
        }
        catch (Exception migrationError)
        {
            logger.LogWarning(migrationError, "Could not check the database migrations. Trace ID {TraceId}.", context.TraceIdentifier);

            return false;
        }
    }
}
