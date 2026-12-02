using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.Common.Exceptions;

namespace NewHeap.Platform.AspNet.Common.Filters;

/// <summary>
/// Returns <c>400</c> for a client filter that collection processing rejected in an MVC action that
/// does not handle <see cref="InvalidFilterCollectionResultException"/> itself, such as a custom list
/// action that calls <c>GetCollectionResultModel</c>, instead of the <c>500</c> of an unhandled
/// exception. The body is the one the base controllers' collection actions return: the exception's
/// message under the empty model-state key, for example <c>{"": ["Invalid operator 'EQUALS'"]}</c>.
/// </summary>
/// <remarks>
/// <c>AddNewHeapPlatformAspNetCommon</c> adds the filter to every MVC action. Remove it with
/// <c>ConfigureMvc(options =&gt; options.Filters.RemoveType&lt;NhInvalidCollectionFilterExceptionFilter&gt;())</c>
/// when the application maps the exception itself.
/// </remarks>
public sealed class NhInvalidCollectionFilterExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.ExceptionHandled || context.Exception is not InvalidFilterCollectionResultException exception)
        {
            return;
        }

        context.HttpContext.RequestServices
            .GetService<ILogger<NhInvalidCollectionFilterExceptionFilter>>()?
            .LogDebug("Rejected a collection filter with {FailureCode}: {Reason}", exception.Code, exception.Message);

        context.ModelState.AddModelError(string.Empty, exception.Message);
        context.Result = new BadRequestObjectResult(context.ModelState);
        context.ExceptionHandled = true;
    }
}
