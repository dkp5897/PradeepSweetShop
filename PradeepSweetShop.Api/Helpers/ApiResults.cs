using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Security;

namespace PradeepSweetShop.Api.Helpers;

public static class ApiResults
{
    public static CustomerActor Customer(this ClaimsPrincipal user) => new(
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty,
        Guid.TryParse(user.FindFirstValue("session_id"), out var session) ? session : Guid.Empty,
        DateTime.TryParse(user.FindFirstValue("verified_at"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var time) ? time : null);

    public static IActionResult ToAction(this AppResult result, ControllerBase controller, string? action = null, string key = "id")
    {
        if (result.TotalCount is { } total) controller.Response.Headers["X-Total-Count"] = total.ToString();
        if (result.Outcome == Outcome.RateLimited) controller.Response.Headers.RetryAfter = "60";
        return result.Outcome switch
        {
            Outcome.Created => controller.CreatedAtAction(action, new RouteValueDictionary { [key] = result.ResourceId }, result.Value),
            Outcome.Success => controller.Ok(result.Value),
            Outcome.Empty => controller.NoContent(),
            Outcome.Invalid => controller.BadRequest(result.Value),
            Outcome.Missing => controller.NotFound(result.Value),
            Outcome.Conflict => controller.Conflict(result.Value),
            Outcome.Unauthenticated => controller.Unauthorized(result.Value),
            Outcome.Forbidden => controller.StatusCode(403, result.Value),
            Outcome.RateLimited => controller.StatusCode(429, result.Value),
            Outcome.Unavailable => controller.StatusCode(503, result.Value),
            _ => throw new InvalidOperationException("Unknown application outcome.")
        };
    }
}
