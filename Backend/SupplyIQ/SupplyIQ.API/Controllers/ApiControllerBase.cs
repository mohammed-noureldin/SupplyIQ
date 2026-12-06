using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Common;

namespace SupplyIQ.API.Controllers;

/// <summary>
/// Base controller providing consistent mapping from <see cref="ServiceResult{T}"/>
/// to HTTP responses across SupplyIQ controllers.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult FromServiceResult<T>(ServiceResult<T> result)
    {
        if (!result.Succeeded)
        {
            return StatusCode(result.StatusCode, new
            {
                message = result.ErrorMessage,
                errors = result.Errors
            });
        }

        if (result.StatusCode == StatusCodes.Status204NoContent)
        {
            return NoContent();
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    protected IActionResult CreatedFromServiceResult<T>(
        ServiceResult<T> result,
        string actionName,
        Func<T, object> routeValuesFactory)
    {
        if (!result.Succeeded)
        {
            return StatusCode(result.StatusCode, new
            {
                message = result.ErrorMessage,
                errors = result.Errors
            });
        }

        return CreatedAtAction(actionName, routeValuesFactory(result.Data!), result.Data);
    }
}
