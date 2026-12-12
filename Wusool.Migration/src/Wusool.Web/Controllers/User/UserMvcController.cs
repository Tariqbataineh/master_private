using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Wusool.Web.Controllers.User;

// MVC actions retain explicit body binding for dynamic forms. Compatibility /api
// routes remain until Organization/Admin and other consumers have migrated.
[UserMvcValidation]
public abstract class UserMvcController : Controller;

[AttributeUsage(AttributeTargets.Class)]
public sealed class UserMvcValidationAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.ModelState.IsValid) return;
        var problem = new ValidationProblemDetails(context.ModelState) { Status = 400, Title = "Validation failed." };
        problem.Extensions["code"] = "VALIDATION_ERROR";
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        context.Result = new BadRequestObjectResult(problem);
    }
}
