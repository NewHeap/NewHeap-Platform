using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.Common.Exceptions;

namespace NewHeap.Platform.AspNet.Common.Filters;

/// <summary>
/// Returns <c>400</c> for a client filter that collection processing rejected in an MVC action that
/// does not handle <see cref="InvalidFilterCollectionResultException"/> itself, such as a custom list
/// action that calls <c>GetCollectionResultModel</c>. The body is the failed
/// <see cref="InvalidFilterCollectionResultException.ToTaskResult()"/> as model state: the failure code
/// as the error's name and its translation key as the message, the same as the base controllers'
/// collection actions return. The offending key, operator or value goes to the debug log only.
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

        var modelState = new ModelStateDictionary();
        exception.ToTaskResult().ApplyToModelState(modelState);

        context.Result = new BadRequestObjectResult(modelState);
        context.ExceptionHandled = true;
    }
}
