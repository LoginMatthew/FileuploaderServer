using System.Text.Json;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace FileUploaderServer.Tests;

public sealed class ApiExceptionHandlerTests
{
    [Fact]
    public async Task LogsExceptionAndReturnsStableCodeWithTraceIdentifier()
    {
        var logger = new RecordingLogger<ApiExceptionHandler>();
        var handler = new ApiExceptionHandler(logger);
        var exception = new InvalidOperationException("Internal test detail.");
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        using var response = new MemoryStream();
        var context = new DefaultHttpContext
        {
            TraceIdentifier = "test-trace",
            RequestServices = services
        };
        context.Response.Body = response;

        Assert.True(await handler.TryHandleAsync(context, exception, TestContext.Current.CancellationToken));

        Assert.Equal(LogLevel.Error, logger.Level);
        Assert.Same(exception, logger.Exception);
        Assert.Contains(context.TraceIdentifier, logger.Message);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);

        response.Position = 0;
        using var json = await JsonDocument.ParseAsync(response, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("errorServer", json.RootElement.GetProperty("code").GetString());
        Assert.Equal(context.TraceIdentifier, json.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain(exception.Message, json.RootElement.GetRawText());
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public LogLevel Level { get; private set; }
        public string Message { get; private set; } = "";
        public Exception? Exception { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Level = logLevel;
            Exception = exception;
            Message = formatter(state, exception);
        }
    }
}
