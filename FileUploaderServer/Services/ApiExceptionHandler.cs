using FileUploaderServer.Context;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace FileUploaderServer.Services;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var traceId = context.TraceIdentifier;
        var endpoint = context.GetEndpoint()?.DisplayName;

        if (exception is DbUpdateConcurrencyException)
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
        if (exception.GetBaseException() is not MySqlException databaseError)
            return false;

        if (databaseError.Number == 1049)
            return true;

        if (databaseError.Number is not (1054 or 1146) || context.RequestServices.GetService<AppDbContext>() is not { } db)
            return false;

        try
        {
            return (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any();
        }
        catch (MySqlException migrationError)
        {
            logger.LogWarning(migrationError, "Could not check the database migrations. Trace ID {TraceId}.", context.TraceIdentifier);

            return false;
        }
    }
}
