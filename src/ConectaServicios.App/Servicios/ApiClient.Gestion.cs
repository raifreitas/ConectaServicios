using System.Net;
using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

internal sealed record CartDestination(int Id, string Display);
internal sealed record SellerApplication(string EstadoSolicitud, DateTimeOffset FechaSolicitudUtc,
    DateTimeOffset? FechaRevisionUtc, string? MotivoRevision);

public sealed partial class ApiClient
{
    private const string SellerReviewPath = "api/administracion/solicitudes-prestador";

    internal async Task<SellerApplication?> SellerApplicationAsync(CancellationToken ct = default)
    {
        try { return await RequestAsync<SellerApplication>(HttpMethod.Get, "api/cuenta/prestador/solicitud", authenticated: true, ct: ct); }
        catch (ApiError ex) when (ex.Status == HttpStatusCode.NotFound) { return null; }
    }

    internal Task<SellerApplication> SubmitSellerApplicationAsync(JsonObject body) =>
        RequestAsync<SellerApplication>(HttpMethod.Post, "api/cuenta/prestador", body, authenticated: true);

    internal Task<JsonNode> PendingSellerApplicationsAsync(int page, CancellationToken ct) =>
        ReadAsync($"{SellerReviewPath}?pagina={page}", ct);

    internal Task<SellerApplication> ReviewSellerApplicationAsync(int accountId, string? reason) => reason is null
        ? RequestAsync<SellerApplication>(HttpMethod.Post, $"{SellerReviewPath}/{accountId}/aprobar", authenticated: true)
        : RequestAsync<SellerApplication>(HttpMethod.Post, $"{SellerReviewPath}/{accountId}/rechazar",
            new JsonObject { ["motivo"] = reason }, authenticated: true);

    internal async Task<CartDestination[]> CheckoutDestinationsAsync(int businessId, bool homeDelivery)
    {
        if (homeDelivery)
        {
            var addresses = await ReadAsync("api/cuenta/direcciones");
            return addresses.AsArray().Select(x => new CartDestination(x!["direccionId"]!.GetValue<int>(),
                x["linea"]?.ToString() ?? "Dirección")).ToArray();
        }

        var sites = await ReadAsync($"api/catalogo/negocios/{businessId}/sedes-recojo", authenticated: SignedIn);
        return sites.AsArray().Select(x => new CartDestination(x!["sedeId"]!.GetValue<int>(),
            $"{x["nombre"]} · {x["direccion"]}")).ToArray();
    }

    internal Task<JsonNode> ReadAsync(string path, CancellationToken ct = default, bool authenticated = true) =>
        RequestAsync<JsonNode>(HttpMethod.Get, path, authenticated: authenticated, ct: ct);

    internal Task<JsonNode> SaveAsync(string path, JsonObject? body, bool create = false) =>
        RequestAsync<JsonNode>(create ? HttpMethod.Post : HttpMethod.Put, path, body, authenticated: true);

    internal Task<JsonNode> DeleteAsync(string path) =>
        RequestAsync<JsonNode>(HttpMethod.Delete, path, authenticated: true);
}
