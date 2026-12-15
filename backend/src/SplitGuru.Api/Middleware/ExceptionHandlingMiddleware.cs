using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Domain.Exceptions;

namespace SplitGuru.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (status, title, code, detail) = exception switch
        {
            ValidationDomainException v => (HttpStatusCode.BadRequest, "Validation Error", v.Code, v.Message),
            NotFoundDomainException nf => (HttpStatusCode.NotFound, "Not Found", nf.Code, nf.Message),
            ForbiddenDomainException fb => (HttpStatusCode.Forbidden, "Forbidden", fb.Code, fb.Message),
            ConflictDomainException cf => (HttpStatusCode.Conflict, "Conflict", cf.Code, cf.Message),
            UnauthorizedAccessException ua => (HttpStatusCode.Unauthorized, "Unauthorized", "unauthorized", ua.Message),
            _ => (HttpStatusCode.InternalServerError, "Internal Server Error", "internal_error", "An unexpected error occurred.")
        };

        if ((int)status >= 500)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        else
        {
            _logger.LogWarning("Domain error ({Code}) for {Method} {Path}: {Message}", code, context.Request.Method, context.Request.Path, detail);
        }

        var problem = new ProblemDetails
        {
            Status = (int)status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = context.TraceIdentifier;

        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
