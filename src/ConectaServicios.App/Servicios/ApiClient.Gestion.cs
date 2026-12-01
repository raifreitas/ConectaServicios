using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

internal sealed record CartDestination(int Id, string Display);

public sealed partial class ApiClient
{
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
