using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ConectaServicios.Api;

internal sealed class AutenticacionServicio(ReservasDb db, IPasswordHasher<Cuenta> hasher,
    IOptionsMonitor<BearerTokenOptions> opciones)
{
    internal enum FalloRegistro
    {
        CorreoInvalido,
        ContrasenaInvalida,
        NombresInvalidos,
        CorreoDuplicado,
        AceptacionesFaltantes
    }

    internal async Task<(Sesion? Sesion, FalloRegistro? Fallo)> Registrar(Registro datos, CancellationToken ct)
    {
        if (!datos.AceptaTerminos || !datos.AceptaPrivacidad)
            return (null, FalloRegistro.AceptacionesFaltantes);
        var correo = datos.Correo?.Trim().ToLowerInvariant();
        if (!DatosPerfil.CorreoValido(correo))
            return (null, FalloRegistro.CorreoInvalido);
        if (!DatosPerfil.ContrasenaValida(datos.Contrasena))
            return (null, FalloRegistro.ContrasenaInvalida);
        var nombres = datos.Nombres?.Trim();
        var paterno = datos.ApellidoPaterno?.Trim();
        var materno = datos.ApellidoMaterno?.Trim();
        if (!DatosPerfil.NombresValidos(nombres, paterno, materno))
            return (null, FalloRegistro.NombresInvalidos);

        var cuenta = new Cuenta
        {
            Correo = correo!, Nombres = nombres!, ApellidoPaterno = paterno!,
            ApellidoMaterno = string.IsNullOrEmpty(materno) ? null : materno
        };
        cuenta.ContrasenaHash = hasher.HashPassword(cuenta, datos.Contrasena);
        db.Clientes.Add(new Cliente { Cuenta = cuenta });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Cuenta, perfil y aceptaciones se confirman juntos.
            await db.SaveChangesAsync(ct);
            await Aceptaciones.Registrar(db, cuenta.CuentaId, "CLIENTE_TERMINOS", ct);
            await Aceptaciones.Registrar(db, cuenta.CuentaId, "CLIENTE_PRIVACIDAD", ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException error) when (error.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return (null, FalloRegistro.CorreoDuplicado);
        }
        return (AbrirSesion(cuenta), null);
    }

    internal async Task<Sesion?> Ingresar(Login datos, CancellationToken ct)
    {
        var correo = datos.Correo?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(correo) || correo.Length > 254 || string.IsNullOrEmpty(datos.Contrasena) || datos.Contrasena.Length > 128)
            return null;
        var cuenta = await db.Cuentas.FirstOrDefaultAsync(x => x.Correo == correo && x.Estado == "ACTIVA", ct);
        if (cuenta is null)
            return null;
        PasswordVerificationResult verificacion;
        try
        {
            verificacion = hasher.VerifyHashedPassword(cuenta, cuenta.ContrasenaHash, datos.Contrasena);
        }
        catch (FormatException)
        {
            return null;
        }
        if (verificacion == PasswordVerificationResult.Failed)
            return null;
        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
        {
            cuenta.ContrasenaHash = hasher.HashPassword(cuenta, datos.Contrasena);
            await db.SaveChangesAsync(ct);
        }
        return AbrirSesion(cuenta);
    }

    private Sesion AbrirSesion(Cuenta cuenta)
    {
        const string esquema = BearerTokenDefaults.AuthenticationScheme;
        var config = opciones.Get(esquema);
        var ahora = DateTimeOffset.UtcNow;
        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, cuenta.CuentaId.ToString())], esquema);
        var propiedades = new AuthenticationProperties { IssuedUtc = ahora, ExpiresUtc = ahora + config.BearerTokenExpiration };
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identidad), propiedades, esquema);
        return new Sesion(config.BearerTokenProtector.Protect(ticket), (int)config.BearerTokenExpiration.TotalSeconds, "Bearer");
    }
}
