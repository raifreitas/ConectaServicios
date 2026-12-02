using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed record NotificacionCompraItem(int NotificacionId, int PagoId, string Titulo, string Mensaje, DateTime FechaUtc, bool Leida);

internal static class NotificacionesCompra
{
    internal static void MapNotificacionesCompra(this WebApplication app)
    {
        var grupo = app.MapGroup("/api/notificaciones").RequireAuthorization(Permisos.CuentaActiva).WithTags("Notificaciones");
        grupo.MapGet("", async (ClaimsPrincipal usuario, ReservasDb db, CancellationToken ct) =>
            Results.Ok(await db.Database.SqlQuery<NotificacionCompraItem>($"""
                SELECT NotificacionId,PagoId,Titulo,Mensaje,FechaUtc,Leida
                FROM dbo.NotificacionCompra WHERE CuentaId={usuario.IdCuenta()}
                ORDER BY FechaUtc DESC
                """).ToListAsync(ct)));
        grupo.MapPut("/{id:int}/leida", async (int id, ClaimsPrincipal usuario, ReservasDb db, CancellationToken ct) =>
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE dbo.NotificacionCompra SET Leida=1 WHERE NotificacionId={id} AND CuentaId={usuario.IdCuenta()}
                """, ct) == 1 ? Results.NoContent() : Results.NotFound());
    }
}

internal sealed record CorreoCompraPendiente(int NotificacionId, string Correo, string Titulo, string Mensaje);

internal sealed class CorreosCompra(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<CorreosCompra> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try { await EnviarPendientes(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogError(ex, "No se pudieron procesar los correos de compra"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task EnviarPendientes(CancellationToken ct)
    {
        var host = configuration["Correo:Host"];
        var remitente = configuration["Correo:Remitente"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(remitente)) return;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReservasDb>();
        var pendientes = await db.Database.SqlQuery<CorreoCompraPendiente>($"""
            SELECT TOP (20) n.NotificacionId,c.Correo,n.Titulo,n.Mensaje
            FROM dbo.NotificacionCompra n JOIN dbo.Cuenta c ON c.CuentaId=n.CuentaId
            WHERE n.CorreoEnviadoUtc IS NULL ORDER BY n.NotificacionId
            """).ToListAsync(ct);
        using var smtp = new SmtpClient(host, int.TryParse(configuration["Correo:Puerto"], out var puerto) ? puerto : 587)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(configuration["Correo:Usuario"], configuration["Correo:Clave"])
        };
        foreach (var item in pendientes)
        {
            try
            {
                using var mensaje = new MailMessage(remitente, item.Correo, item.Titulo, item.Mensaje);
                await smtp.SendMailAsync(mensaje, ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE dbo.NotificacionCompra SET CorreoEnviadoUtc=SYSUTCDATETIME()
                    WHERE NotificacionId={item.NotificacionId} AND CorreoEnviadoUtc IS NULL
                    """, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogError(ex, "Falló el correo de la notificación {Id}", item.NotificacionId); }
        }
    }
}
