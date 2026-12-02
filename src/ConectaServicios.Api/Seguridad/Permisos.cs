using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed record PerfilRequerido(string Nombre) : IAuthorizationRequirement;

internal static class Permisos
{
    internal const string CuentaActiva = "CuentaActiva";
    internal const string Cliente = "Cliente";
    internal const string Prestador = "Prestador";
    internal const string OperadorNegocio = "OperadorNegocio";
    internal const string Administrador = "Administrador";

    internal static void AgregarPermisos(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            foreach (var nombre in new[] { CuentaActiva, Cliente, Prestador, Administrador, OperadorNegocio })
                options.AddPolicy(nombre, policy => policy.RequireAuthenticatedUser()
                    .AddRequirements(new PerfilRequerido(nombre)));
        });
        services.AddScoped<IAuthorizationHandler, VerificarPerfil>();
    }
}

internal sealed class VerificarPerfil(ReservasDb db) : AuthorizationHandler<PerfilRequerido>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PerfilRequerido requirement)
    {
        if (!int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var cuentaId))
            return;
        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        // Consultar permisos vigentes evita conservar privilegios revocados en un token anterior.
        var permitido = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.Cuenta c
            WHERE c.CuentaId={cuentaId} AND c.Estado='ACTIVA' AND (
                {requirement.Nombre}='CuentaActiva'
                OR ({requirement.Nombre}='Cliente' AND EXISTS (SELECT 1 FROM dbo.Cliente p WHERE p.CuentaId=c.CuentaId))
                OR ({requirement.Nombre}='Prestador' AND EXISTS (SELECT 1 FROM dbo.Prestador p WHERE p.CuentaId=c.CuentaId AND p.EstadoSolicitud='APROBADO'))
                OR ({requirement.Nombre}='OperadorNegocio' AND (
                    EXISTS(SELECT 1 FROM dbo.Prestador p WHERE p.CuentaId=c.CuentaId AND p.EstadoSolicitud='APROBADO')
                    OR EXISTS(SELECT 1 FROM dbo.EmpleadoNegocio e JOIN dbo.Negocio n ON n.NegocioId=e.NegocioId
                        JOIN dbo.Cuenta titular ON titular.CuentaId=n.PrestadorId
                        WHERE e.CuentaId=c.CuentaId AND e.Activo=1 AND n.Estado='ACTIVO' AND titular.Estado='ACTIVA')))
                OR ({requirement.Nombre}='Administrador' AND EXISTS (SELECT 1 FROM dbo.Administrador p WHERE p.CuentaId=c.CuentaId)))
            """).SingleAsync(ct);
        if (permitido == 1)
            context.Succeed(requirement);
    }
}
