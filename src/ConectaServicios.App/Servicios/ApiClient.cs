using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

namespace ConectaServicios.Cliente;

public sealed record ServiceItem(int ServicioId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    string Negocio, string Categoria, decimal Precio, int DuracionMinutos, bool AdmiteDomicilio, double? DistanciaMetros = null);
public sealed record ServicePageResult(ServiceItem[] Items, int Total, int Pagina, int TamanoPagina);
public sealed record ProductItem(int ProductoId, int NegocioId, int CategoriaId, string Nombre, string? Descripcion,
    decimal Precio, bool ControlaStock, int? StockDisponible, bool Activo, double? DistanciaMetros = null,
    string? Negocio = null, string? Categoria = null, string? TelefonoWhatsApp = null, int Ventas = 0, int VentasNegocio = 0,
    int? ArticuloId = null, string? Marca = null, string? Presentacion = null)
{
    internal int MaximumOrderQuantity => ControlaStock ? Math.Clamp(StockDisponible ?? 0, 0, 10000) : 10000;
}
public sealed record ProductPageResult(ProductItem[] Items, int Total, int Pagina);
internal sealed record OrderLine(int ProductoId, int Cantidad);
internal sealed record OrderRequest(int NegocioId, Guid ClaveOperacion, IReadOnlyList<OrderLine> Productos,
    string? ModalidadEntrega = null, int? DireccionEntregaId = null, int? SedeRecojoId = null);
internal sealed record OrderItem(int ReservaProductoId, int NegocioId, string Estado, DateTimeOffset FechaReservaUtc, decimal Total,
    string? ModalidadEntrega = null, string? DireccionEntrega = null, int? DireccionEntregaId = null, int? SedeRecojoId = null,
    string? SedeRecojoDireccion = null);
internal sealed record PaymentItem(int PagoId, int? ReservaId, int? ReservaProductoId, decimal Monto,
    string MetodoPago, string Estado, string? ReferenciaPasarela, bool Simulado);
internal sealed record PaymentRequest(int? ReservaId, int? ReservaProductoId, string MetodoPago, Guid ClaveOperacion);
internal sealed record PaymentEvent(Guid EventoId, string NumeroTarjeta);
internal sealed record PurchaseNotification(int NotificacionId, int PagoId, string Titulo, string Mensaje, DateTime FechaUtc, bool Leida);
public sealed record Slot(int TurnoId, string Profesional, string Sede, string Direccion, DateTimeOffset InicioUtc, DateTimeOffset FinUtc, string Estado);
public sealed record Booking(int ReservaId, string Servicio, string Profesional, string Sede, DateTimeOffset InicioUtc, decimal PrecioAcordado, string Estado)
{
    public byte[] Version { get; init; } = [];
}
internal sealed record AccountProfile(bool EsPrestador, bool EsCliente, bool EsAdministrador);
internal sealed record OwnBusiness(int NegocioId, string NombreComercial);
internal sealed record CollaboratorBusiness(int NegocioId, string NombreComercial, string Rol, bool GestionaReservas, bool GestionaPedidos);
internal sealed record ReceiptItem(int ComprobanteId, int PagoId, string TipoComprobante, string Serie, int Correlativo,
    string EmisorRuc, string EmisorRazonSocial, string ReceptorTipoDocumento, string ReceptorNumeroDocumento,
    string ReceptorNombre, DateTimeOffset FechaEmisionUtc, string Aviso);
internal sealed record ReceiptRequest(string Serie, string ReceptorTipoDocumento, string ReceptorNumeroDocumento, string ReceptorNombre);
internal sealed record Session(string AccessToken, int ExpiresIn, string TokenType);
internal sealed record ApiProblem(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
internal sealed class ApiError(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}

public sealed partial class ApiClient
{
    internal const int ProductPageSize = 20;

    private readonly HttpClient http = new(new NgrokWarningHandler()) { Timeout = TimeSpan.FromSeconds(18) };

    private sealed class NgrokWarningHandler() : DelegatingHandler(CreateTransport())
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri is { Scheme: "https", Host: "prankster-glimmer-lilly.ngrok-free.dev", Port: 443 })
                request.Headers.Add("ngrok-skip-browser-warning", "1");

            return base.SendAsync(request, ct);
        }
    }

    private static HttpMessageHandler CreateTransport()
    {
#if ANDROID && !DEBUG && !CONECTASERVICIOS_DEMO_HOTSPOT
        // El transporte nativo de Android cerró conexiones del túnel antes de completar la respuesta.
        return new SocketsHttpHandler { AllowAutoRedirect = false };
#else
        return new HttpClientHandler { AllowAutoRedirect = false };
#endif
    }
#if ANDROID
    private readonly string endpoint = typeof(ApiClient).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "ConectaServiciosApiUrl")?.Value ?? "";
    private const string InvalidEndpointMessage = "Configura una dirección HTTPS para la API en la compilación de Android.";
#else
    private readonly string endpoint = Environment.GetEnvironmentVariable("CONECTASERVICIOS_API_URL") ?? "http://localhost:5143";
    private const string InvalidEndpointMessage = "CONECTASERVICIOS_API_URL debe indicar una dirección HTTPS o HTTP local.";
#endif
    private string? token;
    private DateTimeOffset expiry;

    public bool SignedIn => token != null && DateTimeOffset.UtcNow < expiry;
    private Uri ImageUri(string kind, int id) => new(GetEndpoint(), $"api/imagenes/{kind}/{id}");

    internal ImageSource ApiImage(string kind, int id) =>
        ImageSource.FromStream(async ct =>
        {
            try
            {
                var bytes = await http.GetByteArrayAsync(ImageUri(kind, id), ct);
                return new MemoryStream(bytes, writable: false);
            }
            catch (HttpRequestException) { return null!; }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null!; }
        });

    internal async Task UploadImageAsync(string kind, int id, FileResult file)
    {
        if (!SignedIn) throw new InvalidOperationException("Inicia sesión para subir imágenes.");
        await using var stream = await file.OpenReadAsync();
        using var form = new MultipartFormDataContent();
        using var content = new StreamContent(stream);
        form.Add(content, "archivo", file.FileName);
        using var request = new HttpRequestMessage(HttpMethod.Put, ImageUri(kind, id)) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
    }
    internal int SessionVersion { get; private set; }

    public void SignOut()
    {
        token = null;
        SessionVersion++;
    }

    public async Task AuthenticateAsync(string correo, string contrasena, string? nombres = null,
        string? apellidoPaterno = null, string? apellidoMaterno = null,
        bool aceptaTerminos = false, bool aceptaPrivacidad = false)
    {
        bool register = nombres != null;
        var credentials = register ? (object)new { correo, contrasena, nombres, apellidoPaterno, apellidoMaterno, aceptaTerminos, aceptaPrivacidad }
                                   : new { correo, contrasena };
        var session = await RequestAsync<Session>(HttpMethod.Post, register ? "api/auth/registro" : "api/auth/login", credentials);
        if (string.IsNullOrWhiteSpace(session.AccessToken) || session.ExpiresIn <= 0)
            throw new InvalidDataException("La API devolvió una sesión no válida.");
        token = session.AccessToken;
        expiry = DateTimeOffset.UtcNow.AddSeconds(session.ExpiresIn);
        SessionVersion++;
    }

    public Task<ServicePageResult> SearchAsync(string query, int page, CancellationToken ct, Location? ubicacion = null) =>
        RequestAsync<ServicePageResult>(HttpMethod.Get,
            "api/servicios?buscar=" + Uri.EscapeDataString(query) + $"&pagina={page}&tamanoPagina=20" + LocationQuery(ubicacion), authenticated: SignedIn, ct: ct);

    public Task<ProductPageResult> SearchProductsAsync(string query, int page, CancellationToken ct, Location? ubicacion = null,
        string? orden = null, string? marca = null, int? articuloId = null, int? radioMetros = null, bool disponible = false) =>
        RequestAsync<ProductPageResult>(HttpMethod.Get,
            "api/productos?buscar=" + Uri.EscapeDataString(query) + $"&pagina={page}" + LocationQuery(ubicacion)
            + (orden is null ? "" : "&orden=" + Uri.EscapeDataString(orden))
            + (marca is null ? "" : "&marca=" + Uri.EscapeDataString(marca))
            + (articuloId is null ? "" : $"&articuloId={articuloId}")
            + (radioMetros is null ? "" : $"&radioMetros={radioMetros}")
            + (disponible ? "&disponible=true" : ""), authenticated: SignedIn, ct: ct);

    public Task<ProductPageResult> ProductsByBusinessAsync(int businessId, CancellationToken ct, int page = 1) =>
        RequestAsync<ProductPageResult>(HttpMethod.Get,
            $"api/productos?negocioId={businessId}&pagina={page}", authenticated: SignedIn, ct: ct);

    public Task<Slot[]> SlotsAsync(int serviceId, CancellationToken ct) =>
        RequestAsync<Slot[]>(HttpMethod.Get, $"api/servicios/{serviceId}/agenda", authenticated: SignedIn, ct: ct);

    public Task<Booking[]> MyBookingsAsync(CancellationToken ct) =>
        RequestAsync<Booking[]>(HttpMethod.Get, "api/reservas", authenticated: true, ct: ct);

    public Task<Booking> BookAsync(int servicioId, int turnoId) =>
        RequestAsync<Booking>(HttpMethod.Post, "api/reservas", new { servicioId, turnoId }, authenticated: true);

    internal Task<OrderItem> PlaceOrderAsync(OrderRequest order) =>
        RequestAsync<OrderItem>(HttpMethod.Post, "api/reservas-productos", order, authenticated: true);

    internal Task<OrderItem[]> MyOrdersAsync(CancellationToken ct) =>
        RequestAsync<OrderItem[]>(HttpMethod.Get, "api/reservas-productos", authenticated: true, ct: ct);

    internal Task<PaymentItem[]> PaymentsAsync(CancellationToken ct = default) =>
        RequestAsync<PaymentItem[]>(HttpMethod.Get, "api/pagos", authenticated: true, ct: ct);

    internal Task<PurchaseNotification[]> NotificationsAsync(CancellationToken ct = default) =>
        RequestAsync<PurchaseNotification[]>(HttpMethod.Get, "api/notificaciones", authenticated: true, ct: ct);

    internal Task<PaymentItem> PaymentAsync(int id, CancellationToken ct = default) =>
        RequestAsync<PaymentItem>(HttpMethod.Get, $"api/pagos/{id}", authenticated: true, ct: ct);

    internal Task<PaymentItem> CreatePaymentAsync(PaymentRequest payment) =>
        RequestAsync<PaymentItem>(HttpMethod.Post, "api/pagos", payment, authenticated: true);

    internal Task<PaymentItem> SimulatePaymentAsync(int id, PaymentEvent paymentEvent) =>
        RequestAsync<PaymentItem>(HttpMethod.Post, $"api/pagos/{id}/simular", paymentEvent, authenticated: true);

    internal Task<AccountProfile> AccountAsync(CancellationToken ct) =>
        RequestAsync<AccountProfile>(HttpMethod.Get, "api/cuenta", authenticated: true, ct: ct);

    internal Task<CollaboratorBusiness[]> CollaborationsAsync(CancellationToken ct) =>
        RequestAsync<CollaboratorBusiness[]>(HttpMethod.Get, "api/cuenta/negocios-colaborador", authenticated: true, ct: ct);

    internal Task<OwnBusiness[]> OwnBusinessesAsync(CancellationToken ct) =>
        RequestAsync<OwnBusiness[]>(HttpMethod.Get, "api/negocios", authenticated: true, ct: ct);

    internal Task<Booking[]> BusinessBookingsAsync(int id, CancellationToken ct = default) =>
        RequestAsync<Booking[]>(HttpMethod.Get, $"api/negocios/{id}/reservas", authenticated: true, ct: ct);

    internal Task<OrderItem[]> BusinessOrdersAsync(int id, CancellationToken ct) =>
        RequestAsync<OrderItem[]>(HttpMethod.Get, $"api/negocios/{id}/reservas-productos", authenticated: true, ct: ct);

    internal Task<Booking> ConfirmBookingAsync(Booking booking) =>
        RequestAsync<Booking>(HttpMethod.Put, $"api/reservas/{booking.ReservaId}/estado",
            new { estado = "CONFIRMADA", version = booking.Version }, authenticated: true);

    internal async Task<ReceiptItem?> ReceiptAsync(int paymentId, CancellationToken ct = default)
    {
        try { return await RequestAsync<ReceiptItem>(HttpMethod.Get, $"api/pagos/{paymentId}/comprobante", authenticated: true, ct: ct); }
        catch (ApiError ex) when (ex.Status == HttpStatusCode.NotFound) { return null; }
    }

    internal Task<ReceiptItem> IssueReceiptAsync(int paymentId, ReceiptRequest data) =>
        RequestAsync<ReceiptItem>(HttpMethod.Post, $"api/pagos/{paymentId}/comprobante", data, authenticated: true);

    private bool IsAllowedEndpoint(Uri address)
    {
        if (address.Scheme == Uri.UriSchemeHttps)
            return true;

#if ANDROID && DEBUG
        return address.Scheme == Uri.UriSchemeHttp && address.Host == "10.0.2.2" && address.Port == 5143;
#elif ANDROID && CONECTASERVICIOS_DEMO_HOTSPOT
        return address.Scheme == Uri.UriSchemeHttp && address.Port == 5143
            && address.GetLeftPart(UriPartial.Authority).Equals(endpoint, StringComparison.Ordinal);
#elif ANDROID
        return false;
#else
        return address.Scheme == Uri.UriSchemeHttp && address.IsLoopback;
#endif
    }

    private Uri GetEndpoint()
    {
        if (!Uri.TryCreate(endpoint.TrimEnd('/') + "/", UriKind.Absolute, out var address) ||
            !IsAllowedEndpoint(address))
            throw new InvalidOperationException(InvalidEndpointMessage);
        return address;
    }

    private async Task<T> RequestAsync<T>(HttpMethod method, string path, object? body = null,
        bool authenticated = false, CancellationToken ct = default)
    {
        var address = GetEndpoint();
        using var request = new HttpRequestMessage(method, new Uri(address, path));
        var requestToken = token;
        if (authenticated)
        {
            if (!SignedIn)
                throw new ApiError(HttpStatusCode.Unauthorized, "Tu sesión terminó. Vuelve a ingresar.");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", requestToken);
        }
        if (body != null)
            request.Content = JsonContent.Create(body, body.GetType());
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                if (authenticated && response.StatusCode == HttpStatusCode.Unauthorized && token == requestToken)
                    SignOut();
                ApiProblem? problem = null;
                if ((int)response.StatusCode < 500)
                {
                    try { problem = await response.Content.ReadFromJsonAsync<ApiProblem>(ct); }
                    catch (JsonException) { /* An empty response uses the status-specific message. */ }
                }
                var message = problem?.Errors?.Values.SelectMany(items => items).FirstOrDefault() ?? problem?.Detail;
                throw new ApiError(response.StatusCode, message ?? response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => authenticated ? "Tu sesión terminó. Vuelve a ingresar." : "El correo o la contraseña son incorrectos.",
                    HttpStatusCode.Conflict => problem?.Title ?? "Los datos cambiaron. Actualiza e inténtalo de nuevo.",
                    HttpStatusCode.BadRequest => "Revisa los datos ingresados.",
                    HttpStatusCode.NotFound => "Este registro ya no está disponible.",
                    _ => "La API no pudo completar la operación. Vuelve a intentarlo."
                });
            }
            if (response.StatusCode == HttpStatusCode.NoContent) return default!;
            var result = await response.Content.ReadFromJsonAsync<T>(ct);
            return result ?? throw new InvalidDataException("La API devolvió una respuesta vacía.");
        }
        catch (HttpRequestException)
        {
            throw new IOException($"No se pudo conectar con la API en {address.GetLeftPart(UriPartial.Authority)}. Comprueba que esté en ejecución.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("La API tardó demasiado en responder. Comprueba la conexión.");
        }
        catch (JsonException)
        {
            throw new InvalidDataException("La respuesta de la API tiene un formato inesperado.");
        }
    }
}
