using FileUploaderServer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FileUploaderServer.Controllers;

[AttributeUsage(AttributeTargets.Method)]
public sealed class UploadRequestLimitAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.Request.ContentLength > FileStorage.MaxRequestBytes)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "The upload request is too large.",
                Detail = "Maximum 10 files, 25 MiB per file and 100 MiB per upload."
            })
            {
                StatusCode = StatusCodes.Status413PayloadTooLarge
            };
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
