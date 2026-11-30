namespace ConectaServicios.Api;
internal static class EmpleadosValidacion
{
    internal static string? Rol(string? valor) => valor?.Trim().ToUpperInvariant() switch
    {
        "RECEPCIONISTA" => "RECEPCIONISTA",
        "PEDIDOS" => "PEDIDOS",
        "ENCARGADO" => "ENCARGADO",
        _ => null
    };
}
