using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;

namespace ConectaServicios.Api;

internal sealed class ErroresSql : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is BadHttpRequestException badRequest)
        {
            await Results.Problem("Revisa el formato y los tipos de los datos enviados.", statusCode: badRequest.StatusCode).ExecuteAsync(context);
            return true;
        }
        if (exception.GetBaseException() is not SqlException sql) return false;
        var status = sql.Number switch
        {
            2601 or 2627 or 547 or 1205 or 51001 or 51002 or 51003 or 51005 => 409,
            51006 => 404,
            51007 => 403,
            51008 => 400,
            _ => 0
        };
        if (status == 0) return false;
        var detail = sql.Number is >= 51001 and <= 51008 ? sql.Message
            : "La operación entra en conflicto con los datos actuales. Actualiza y vuelve a intentarlo.";
        await Results.Problem(detail, statusCode: status).ExecuteAsync(context);
        return true;
    }
}
