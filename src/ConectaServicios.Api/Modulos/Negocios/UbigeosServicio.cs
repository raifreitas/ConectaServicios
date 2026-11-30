using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class UbigeosServicio(ReservasDb db)
{
    internal Task<List<DepartamentoItem>> Departamentos(CancellationToken ct) =>
        db.Departamentos.AsNoTracking()
            .OrderBy(d => d.Nombre).ThenBy(d => d.DepartamentoId)
            .Select(d => new DepartamentoItem(d.DepartamentoId, d.Nombre))
            .ToListAsync(ct);

    internal Task<List<ProvinciaItem>> Provincias(string departamentoId, CancellationToken ct) =>
        db.Provincias.AsNoTracking()
            .Where(p => p.DepartamentoId == departamentoId)
            .OrderBy(p => p.Nombre).ThenBy(p => p.ProvinciaId)
            .Select(p => new ProvinciaItem(p.ProvinciaId, p.DepartamentoId, p.Nombre))
            .ToListAsync(ct);

    internal Task<List<DistritoItem>> Distritos(string provinciaId, CancellationToken ct) =>
        db.Distritos.AsNoTracking()
            .Where(d => d.ProvinciaId == provinciaId)
            .OrderBy(d => d.Nombre).ThenBy(d => d.DistritoId)
            .Select(d => new DistritoItem(d.DistritoId, d.ProvinciaId, d.Nombre))
            .ToListAsync(ct);
}
