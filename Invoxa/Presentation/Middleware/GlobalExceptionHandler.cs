using Application.Exceptions;
using Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Presentation.Errors;

namespace Presentation.Middleware;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        IDictionary<string, string[]>? fieldErrors = null;

        var (status, code, message, level) = ex switch
        {
            ValidationException ve =>
                Validation(ve, out fieldErrors),
            NotFoundException nf =>
                (404, ErrorCodes.NotFound, nf.Message, LogLevel.Information),
            BusinessRuleException br =>
                (409, ErrorCodes.BusinessRule, br.Message, LogLevel.Warning),
            ConfirmationRequiredException cr =>
                (409, ErrorCodes.ConfirmationRequired, cr.Message, LogLevel.Information),
            StorageException =>
                (502, ErrorCodes.Storage, "The file storage service is unavailable.", LogLevel.Error),
            ConcurrentModificationException cm =>
                (409, ErrorCodes.ConcurrentModification, cm.Message, LogLevel.Warning),
            ExplanationUnavailableException =>
                (502, ErrorCodes.ExplanationUnavailable,
                "The explanation service is unavailable.", LogLevel.Warning),
            _ => (500, ErrorCodes.Internal, "An unexpected error occurred.", LogLevel.Error)
        };

        logger.Log(level, ex, "{Code} on {Method} {Path} (TraceId {TraceId})",
            code, ctx.Request.Method, ctx.Request.Path, ctx.TraceIdentifier);

        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(
            new ErrorResponse(code, message, ctx.TraceIdentifier, fieldErrors), ct);
        return true;
    }
    
    private static (int, string, string, LogLevel) Validation(
        ValidationException ve, out IDictionary<string, string[]> errors)
    {
        errors = ve.Errors.GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        return (400, ErrorCodes.Validation, "One or more validation errors occurred.", LogLevel.Information);
    }
}