using Microsoft.AspNetCore.Mvc;

namespace FileUploaderServer.Controllers;

internal static class ApiProblem
{
    internal static ObjectResult Create(int status, string code, string title)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["code"] = code;
        var result = new ObjectResult(problem) { StatusCode = status };
        result.ContentTypes.Add("application/problem+json");

        return result;
    }
}
