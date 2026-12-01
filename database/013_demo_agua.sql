:ON ERROR EXIT
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

-- Catálogo ficticio para demostrar la búsqueda por distancia en Iquitos.
IF NOT EXISTS (
    SELECT 1 FROM sys.extended_properties
    WHERE class = 0 AND name = N'ConectaServicios.Demo' AND TRY_CONVERT(int, value) = 1
) OR NOT EXISTS (
    SELECT 1 FROM sys.extended_properties
    WHERE class = 0 AND name = N'ConectaServicios.SeedPresentacion.v1' AND TRY_CONVERT(int, value) = 1
)
    THROW 51013, N'013 requiere una base de demostración con el seed 006.', 1;

DECLARE @Punto geography = geography::Point(-3.749322, -73.244409, 4326);
DECLARE @Datos TABLE (
    Orden int PRIMARY KEY,
    Correo nvarchar(254) NOT NULL,
    Negocio nvarchar(120) NOT NULL,
    Producto nvarchar(120) NOT NULL,
    Precio decimal(10,2) NOT NULL,
    RadioMin int NOT NULL,
    RadioMax int NOT NULL
);
INSERT @Datos (Orden, Correo, Negocio, Producto, Precio, RadioMin, RadioMax)
VALUES (1, N'lucia.presentacion@conectaservicios.invalid', N'Bienestar del Amazonas — Demo', N'Agua sin gas 500 ml', 2.50, 0, 100),
       (2, N'carlos.presentacion@conectaservicios.invalid', N'Amazonía Técnica — Demo', N'Agua mineral 1 L', 4.50, 100, 500);

DECLARE @Sedes TABLE (Orden int PRIMARY KEY, CuentaId int, NegocioId int, SedeId int, DistanciaMetros float);
DECLARE @Categorias int, @Productos int, @Servicios int, @Asignaciones int;

BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @candado int;
    EXEC @candado = sys.sp_getapplock @Resource = N'ConectaServicios.DemoAgua.v1',
        @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
    IF @candado < 0 THROW 51013, N'Otra sesión está preparando el catálogo de agua.', 1;

    INSERT @Sedes (Orden, CuentaId, NegocioId, SedeId, DistanciaMetros)
    SELECT x.Orden, c.CuentaId, n.NegocioId, s.SedeId, metros.Valor
    FROM @Datos x
    JOIN dbo.Cuenta c ON c.Correo = x.Correo AND c.Estado = 'ACTIVA'
    JOIN dbo.Negocio n ON n.PrestadorId = c.CuentaId AND n.NombreComercial = x.Negocio AND n.Estado = 'ACTIVO'
    JOIN dbo.Sede s ON s.NegocioId = n.NegocioId AND s.Nombre = N'Iquitos Centro' AND s.EsPrincipal = 1 AND s.Activa = 1
    JOIN dbo.Direccion d ON d.DireccionId = s.DireccionId AND d.DistritoId = '160101'
    CROSS APPLY (VALUES (CASE WHEN d.Latitud IS NOT NULL AND d.Longitud IS NOT NULL THEN
        geography::Point(CONVERT(float,d.Latitud), CONVERT(float,d.Longitud), 4326).STDistance(@Punto) END)) metros(Valor)
    WHERE metros.Valor > x.RadioMin AND metros.Valor < x.RadioMax;
    IF @@ROWCOUNT <> 2
        THROW 51013, N'013 requiere las sedes activas de 006 con las coordenadas y radios previstos en 012.', 1;

    DECLARE @Titular int, @Negocio int, @Sede int;
    SELECT @Titular = CuentaId, @Negocio = NegocioId, @Sede = SedeId FROM @Sedes WHERE Orden = 1;
    DECLARE @Hoy date = CONVERT(date, DATEADD(hour,-5,SYSUTCDATETIME()));
    DECLARE @Profesional int = (
        SELECT p.ProfesionalId FROM dbo.Profesional p
        WHERE p.NegocioId = @Negocio AND p.CuentaId = @Titular AND p.Activo = 1
          AND EXISTS (SELECT 1 FROM dbo.Horario h WHERE h.ProfesionalId = p.ProfesionalId AND h.SedeId = @Sede
                      AND h.VigenciaDesde <= @Hoy AND (h.VigenciaHasta IS NULL OR h.VigenciaHasta >= @Hoy))
    );
    IF @Profesional IS NULL THROW 51013, N'Falta el profesional de demostración con horario vigente en Iquitos Centro.', 1;

    INSERT dbo.Categoria (Nombre, Ambito)
    SELECT N'Agua y bebidas — Demo', 'AMBOS'
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Categoria WHERE Nombre = N'Agua y bebidas — Demo');
    SET @Categorias = @@ROWCOUNT;
    DECLARE @Categoria int = (SELECT CategoriaId FROM dbo.Categoria WHERE Nombre = N'Agua y bebidas — Demo' AND Ambito = 'AMBOS');
    IF @Categoria IS NULL THROW 51013, N'La categoría de agua existente debe admitir productos y servicios.', 1;

    INSERT dbo.Producto (NegocioId, CategoriaId, Nombre, Descripcion, Precio, ControlaStock, StockDisponible, Activo)
    SELECT s.NegocioId, @Categoria, x.Producto, N'Agua embotellada para la demostración del catálogo cercano.', x.Precio, 1, 24, 1
    FROM @Datos x JOIN @Sedes s ON s.Orden = x.Orden
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Producto p WHERE p.NegocioId = s.NegocioId AND p.Nombre = x.Producto);
    SET @Productos = @@ROWCOUNT;

    INSERT dbo.Servicio (NegocioId, CategoriaId, Nombre, Descripcion, DuracionMinutos, Precio, AdmiteDomicilio, Activo)
    SELECT @Negocio, @Categoria, N'Entrega programada de agua', N'Agenda una visita de treinta minutos para coordinar la entrega.', 30, 10.00, 1, 1
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Servicio WHERE NegocioId = @Negocio AND Nombre = N'Entrega programada de agua');
    SET @Servicios = @@ROWCOUNT;

    DECLARE @Servicio int = (SELECT ServicioId FROM dbo.Servicio WHERE NegocioId = @Negocio AND Nombre = N'Entrega programada de agua');
    INSERT dbo.ProfesionalServicio (ProfesionalId, ServicioId)
    SELECT @Profesional, @Servicio
    WHERE NOT EXISTS (SELECT 1 FROM dbo.ProfesionalServicio WHERE ProfesionalId = @Profesional AND ServicioId = @Servicio);
    SET @Asignaciones = @@ROWCOUNT;

    COMMIT TRANSACTION;
    SELECT @Categorias AS CategoriasInsertadas, @Productos AS ProductosInsertados,
           @Servicios AS ServiciosInsertados, @Asignaciones AS AsignacionesInsertadas;
    SELECT x.Producto, x.Negocio, s.SedeId, d.Latitud, d.Longitud,
           CONVERT(decimal(10,2), s.DistanciaMetros) AS DistanciaMetros, p.StockDisponible
    FROM @Sedes s JOIN @Datos x ON x.Orden = s.Orden
    JOIN dbo.Sede sd ON sd.SedeId = s.SedeId JOIN dbo.Direccion d ON d.DireccionId = sd.DireccionId
    JOIN dbo.Producto p ON p.NegocioId = s.NegocioId AND p.Nombre = x.Producto
    ORDER BY s.Orden;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
