using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal static class ImagenesEndpoints
{
    internal static void MapImagenes(this WebApplication app)
    {
        app.MapGet("/api/imagenes/{tipo}/{id:int}", Obtener).WithTags("Imágenes");
        app.MapPut("/api/imagenes/{tipo}/{id:int}", Guardar).RequireAuthorization(Permisos.CuentaActiva)
            .DisableAntiforgery().WithTags("Imágenes");
        app.MapDelete("/api/imagenes/{tipo}/{id:int}", Eliminar).RequireAuthorization(Permisos.CuentaActiva)
            .WithTags("Imágenes");
    }

    private static string? Tipo(string tipo) => tipo.ToLowerInvariant() switch
    {
        "productos" => "PRODUCTO", "servicios" => "SERVICIO", "cuentas" => "CUENTA", "negocios" => "NEGOCIO", _ => null
    };

    private static async Task<IResult> Obtener(string tipo, int id, ReservasDb db, CancellationToken ct)
    {
        var clave = Tipo(tipo);
        if (clave is null || id < 1) return Results.NotFound();
        if (clave == "NEGOCIO" && !await db.Negocios.AnyAsync(n => n.NegocioId == id && n.Estado == "ACTIVO"
            && db.Cuentas.Any(c => c.CuentaId == n.PrestadorId && c.Estado == "ACTIVA"), ct)) return Results.NotFound();
        var imagen = await db.Database.SqlQueryRaw<ImagenLectura>(
            "SELECT Mime, Contenido FROM dbo.Imagen WHERE Tipo={0} AND EntidadId={1}", clave, id).SingleOrDefaultAsync(ct);
        return imagen is null ? Results.NotFound() : Results.File(imagen.Contenido, imagen.Mime);
    }

    private static async Task<bool> Autorizado(string tipo, int id, int cuenta, ReservasDb db, CancellationToken ct)
    {
        if (tipo == "CUENTA") return id == cuenta;
        if (!await db.Prestadores.AnyAsync(p => p.CuentaId == cuenta && p.EstadoSolicitud == "APROBADO", ct)) return false;
        if (tipo == "NEGOCIO") return await db.Negocios.AnyAsync(n => n.NegocioId == id && n.PrestadorId == cuenta, ct);
        if (tipo == "PRODUCTO")
            return await db.Productos.AnyAsync(x => x.ProductoId == id && db.Negocios.Any(n => n.NegocioId == x.NegocioId && n.PrestadorId == cuenta), ct);
        return await db.Servicios.AnyAsync(x => x.ServicioId == id && db.Negocios.Any(n => n.NegocioId == x.NegocioId && n.PrestadorId == cuenta), ct);
    }

    private static async Task<IResult> Guardar(string tipo, int id, HttpRequest request, ClaimsPrincipal user, ReservasDb db, CancellationToken ct)
    {
        var clave = Tipo(tipo);
        if (clave is null || id < 1) return Results.NotFound();
        if (!await Autorizado(clave, id, user.IdCuenta(), db, ct)) return Results.NotFound();
        if (!request.HasFormContentType) return Results.BadRequest("Envía multipart/form-data con el campo archivo.");
        var form = await request.ReadFormAsync(ct);
        var archivo = form.Files.GetFile("archivo");
        if (archivo is null || archivo.Length is < 1 or > 2097152) return Results.BadRequest("La imagen debe ocupar entre 1 byte y 2 MB.");
        await using var stream = archivo.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, ct);
        var bytes = memory.ToArray();
        var mime = bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff ? "image/jpeg"
            : bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ? "image/png"
            : bytes.Length >= 12 && System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP" ? "image/webp" : null;
        if (mime is null) return Results.BadRequest("Usa una imagen JPEG, PNG o WebP válida.");
        await db.Database.ExecuteSqlRawAsync("UPDATE dbo.Imagen SET Mime={0},Contenido={1},FechaUtc=SYSUTCDATETIME() WHERE Tipo={2} AND EntidadId={3}; IF @@ROWCOUNT=0 INSERT dbo.Imagen(Tipo,EntidadId,Mime,Contenido) VALUES({2},{3},{0},{1})", [mime, bytes, clave, id], ct);
        return Results.Ok(new { Url = $"/api/imagenes/{tipo}/{id}" });
    }

    private static async Task<IResult> Eliminar(string tipo, int id, ClaimsPrincipal user, ReservasDb db, CancellationToken ct)
    {
        var clave = Tipo(tipo);
        if (clave is null || id < 1) return Results.NotFound();
        if (!await Autorizado(clave, id, user.IdCuenta(), db, ct)) return Results.NotFound();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.Imagen WHERE Tipo={0} AND EntidadId={1}", [clave, id], ct);
        return Results.NoContent();
    }

    private sealed class ImagenLectura
    {
        public string Mime { get; set; } = "";
        public byte[] Contenido { get; set; } = [];
    }
}
