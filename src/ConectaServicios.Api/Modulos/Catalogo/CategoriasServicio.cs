using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class CategoriasServicio(ReservasDb db)
{
    internal enum Fallo
    {
        DatosInvalidos,
        NombreDuplicado,
        NoEncontrada,
        AmbitoIncompatible,
        EnUso
    }

    internal Task<List<CategoriaItem>> Listar(CancellationToken ct) =>
        db.Categorias.AsNoTracking()
            .OrderBy(c => c.Nombre).ThenBy(c => c.CategoriaId)
            .Select(c => new CategoriaItem(c.CategoriaId, c.Nombre, c.Ambito))
            .ToListAsync(ct);

    internal async Task<(CategoriaItem? Categoria, Fallo? Error)> Crear(CategoriaDatos datos, CancellationToken ct)
    {
        var normalizados = CategoriasValidacion.Normalizar(datos);
        if (normalizados is null) return (null, Fallo.DatosInvalidos);

        var categoria = new Categoria { Nombre = normalizados.Nombre, Ambito = normalizados.Ambito };
        db.Categorias.Add(categoria);
        try
        {
            await db.SaveChangesAsync(ct);
            return (new CategoriaItem(categoria.CategoriaId, categoria.Nombre, categoria.Ambito), null);
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return (null, Fallo.NombreDuplicado);
        }
    }

    internal async Task<(CategoriaItem? Categoria, Fallo? Error)> Editar(int id, CategoriaDatos datos, CancellationToken ct)
    {
        var normalizados = CategoriasValidacion.Normalizar(datos);
        if (normalizados is null) return (null, Fallo.DatosInvalidos);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            // Las asignaciones de servicios y productos también bloquean la categoría al validar su ámbito.
            var categoria = await db.Categorias.FromSqlInterpolated($"""
                SELECT CategoriaId,Nombre,Ambito FROM dbo.Categoria WITH (UPDLOCK,HOLDLOCK) WHERE CategoriaId={id}
                """).SingleOrDefaultAsync(ct);
            if (categoria is null) return (null, Fallo.NoEncontrada);

            var servicios = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM dbo.Servicio WHERE CategoriaId={id}
                """).SingleAsync(ct);
            var productos = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM dbo.Producto WHERE CategoriaId={id}
                """).SingleAsync(ct);
            if ((servicios > 0 && normalizados.Ambito == "PRODUCTO") ||
                (productos > 0 && normalizados.Ambito == "SERVICIO"))
                return (null, Fallo.AmbitoIncompatible);

            categoria.Nombre = normalizados.Nombre;
            categoria.Ambito = normalizados.Ambito;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (new CategoriaItem(categoria.CategoriaId, categoria.Nombre, categoria.Ambito), null);
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            return (null, Fallo.NombreDuplicado);
        }
    }

    internal async Task<Fallo?> Eliminar(int id, CancellationToken ct)
    {
        try
        {
            var eliminadas = await db.Categorias.Where(c => c.CategoriaId == id).ExecuteDeleteAsync(ct);
            return eliminadas == 0 ? Fallo.NoEncontrada : null;
        }
        catch (Exception ex) when (ex.GetBaseException() is SqlException { Number: 547 })
        {
            return Fallo.EnUso;
        }
    }


}
