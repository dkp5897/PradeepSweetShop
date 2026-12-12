using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PradeepSweetShop.Api.Helpers;

// Use the framework's token validator in this API-only application; MVC's
// view-specific antiforgery attributes require the view-services package.
public sealed class ValidateCustomerCsrfAttribute : Attribute, IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => 1000;
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (HttpMethods.IsGet(context.HttpContext.Request.Method) || HttpMethods.IsHead(context.HttpContext.Request.Method) || HttpMethods.IsOptions(context.HttpContext.Request.Method)) return;
        try { await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext); }
        catch (AntiforgeryValidationException)
        {
            context.Result = new BadRequestObjectResult(new { message = "The security token is missing or expired. Refresh and try again." });
        }
    }
}
