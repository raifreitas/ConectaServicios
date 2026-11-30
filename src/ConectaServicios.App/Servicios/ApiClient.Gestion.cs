using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

public sealed partial class ApiClient
{
    internal Task<JsonNode> ReadAsync(string path, CancellationToken ct = default, bool authenticated = true) =>
        RequestAsync<JsonNode>(HttpMethod.Get, path, authenticated: authenticated, ct: ct);

    internal Task<JsonNode> SaveAsync(string path, JsonObject? body, bool create = false) =>
        RequestAsync<JsonNode>(create ? HttpMethod.Post : HttpMethod.Put, path, body, authenticated: true);

    internal Task<JsonNode> DeleteAsync(string path) =>
        RequestAsync<JsonNode>(HttpMethod.Delete, path, authenticated: true);
}
