using System.ComponentModel.DataAnnotations;

namespace ConectaServicios.Api;

internal static class DatosPerfil
{
    internal static bool ContrasenaValida(string? contrasena) =>
        !string.IsNullOrWhiteSpace(contrasena) && contrasena.Length is >= 10 and <= 128;

    internal static bool CorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && correo.Length <= 254
        && new EmailAddressAttribute().IsValid(correo)
        && System.Net.Mail.MailAddress.TryCreate(correo, out var direccion) && direccion.Address == correo
        && correo[(correo.LastIndexOf('@') + 1)..].Contains('.');

    internal static bool NombresValidos(string? nombres, string? paterno, string? materno) =>
        !string.IsNullOrWhiteSpace(nombres) && nombres.Length <= 100
        && !string.IsNullOrWhiteSpace(paterno) && paterno.Length <= 60 && materno?.Length is not > 60;

    internal static string? Opcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    internal static bool Digitos(string valor) => valor.All(c => c is >= '0' and <= '9');
}
