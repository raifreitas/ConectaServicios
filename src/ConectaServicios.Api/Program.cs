using ConectaServicios.Api;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("ConectaServicios")
    ?? throw new InvalidOperationException("Configura ConnectionStrings__ConectaServicios.");
builder.Services.AddDbContext<ReservasDb>(options => options.UseSqlServer(connection));
builder.Services.AddScoped<AutenticacionServicio>();
builder.Services.AddScoped<CategoriasServicio>();
builder.Services.AddScoped<CatalogoServicio>();
builder.Services.AddScoped<MapaNegociosServicio>();
builder.Services.AddScoped<CuentasServicio>();
builder.Services.AddScoped<DireccionesServicio>();
builder.Services.AddScoped<AdministradoresServicio>();
builder.Services.AddScoped<ValoracionesServicio>();
builder.Services.AddScoped<NegociosServicio>();
builder.Services.AddScoped<EmpleadosServicio>();
builder.Services.AddScoped<ProfesionalesServicio>();
builder.Services.AddScoped<AgendaServicio>();
builder.Services.AddScoped<ReservasServicio>();
builder.Services.AddScoped<PedidosServicio>();
builder.Services.AddScoped<PagosServicio>();
builder.Services.AddHostedService<CorreosCompra>();
builder.Services.AddScoped<ComprobantesServicio>();
builder.Services.AddScoped<ServiciosServicio>();
builder.Services.AddScoped<CatalogoProductosServicio>();
builder.Services.AddScoped<PrestadoresServicio>();
builder.Services.AddScoped<UbigeosServicio>();
builder.Services.AddScoped<IPasswordHasher<Cuenta>, PasswordHasher<Cuenta>>();
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
builder.Services.AgregarPermisos();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErroresSql>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, context, cancellationToken) =>
{
    document.Info.Title = "ConectaServicios";
    document.Info.Description = "Servicios y productos en Iquitos. Precios en soles, fechas ISO 8601 en UTC. Pagos y comprobantes: simulación local sin dinero real ni validez tributaria.";
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Inicia sesión en POST /api/auth/login y pega aquí el accessToken, sin comillas ni el prefijo Bearer."
    };
    return Task.CompletedTask;
}));
builder.Services.AddOpenApi(options => options.AddOperationTransformer((operation, context, cancellationToken) =>
{
    if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
    {
        operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            }];
    }
    return Task.CompletedTask;
}));

var app = builder.Build();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("../openapi/v1.json", "ConectaServicios API v1");
        options.DocumentTitle = "ConectaServicios — Swagger";
    });
}
else
    app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapAutenticacion();
app.MapCatalogo();
app.MapMapa();
app.MapMapaNegocios();
app.MapCategorias();
app.MapServicios();
app.MapReservas();
app.MapCuentas();
app.MapPrestadores();
app.MapUbigeos();
app.MapDirecciones();
app.MapNegocios();
app.MapEmpleados();
app.MapAdministradores();
app.MapProfesionales();
app.MapAgenda();
app.MapValoraciones();
app.MapCatalogoProductos();
app.MapPedidos();
app.MapPagos();
app.MapNotificacionesCompra();
app.MapComprobantes();
app.MapImagenes();
app.MapSalud();
app.Run();
