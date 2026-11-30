using System.Security.Claims;

namespace ConectaServicios.Api;

internal static class IdentidadCuenta
{
    internal static int IdCuenta(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, System.Globalization.CultureInfo.InvariantCulture);
}
