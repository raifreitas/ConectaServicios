:ON ERROR EXIT
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

-- Referencias cartográficas de OpenStreetMap para las sedes ficticias de demostración.
IF NOT EXISTS (
    SELECT 1 FROM sys.extended_properties
    WHERE class = 0 AND name = N'ConectaServicios.Demo'
      AND TRY_CONVERT(int, value) = 1
) OR NOT EXISTS (
    SELECT 1 FROM sys.extended_properties
    WHERE class = 0 AND name = N'ConectaServicios.SeedPresentacion.v1'
      AND TRY_CONVERT(int, value) = 1
)
    THROW 51010, N'012 requiere una base de demostración con el seed 006.', 1;

DECLARE @Propuesta TABLE (
    Orden int PRIMARY KEY,
    Titular nvarchar(254) NOT NULL,
    Negocio nvarchar(120) NOT NULL,
    Sede nvarchar(120) NOT NULL,
    Linea nvarchar(200) NOT NULL,
    Latitud decimal(9,6) NOT NULL,
    Longitud decimal(9,6) NOT NULL
);

INSERT @Propuesta (Orden, Titular, Negocio, Sede, Linea, Latitud, Longitud)
VALUES
    (1, N'prestador.demo@conectaservicios.invalid',
     N'Centro Bienestar Iquitos', N'Iquitos Centro',
     N'Calle de demostración 120', -3.749322, -73.244409),
    (2, N'lucia.presentacion@conectaservicios.invalid',
     N'Bienestar del Amazonas — Demo', N'Iquitos Centro',
     N'Jirón Próspero 120, Iquitos', -3.749914, -73.244072),
    (3, N'lucia.presentacion@conectaservicios.invalid',
     N'Bienestar del Amazonas — Demo', N'Iquitos Tacna',
     N'Calle Tacna 320, Iquitos', -3.747878, -73.252216),
    (4, N'carlos.presentacion@conectaservicios.invalid',
     N'Amazonía Técnica — Demo', N'Iquitos Centro',
     N'Jirón Próspero 140, Iquitos', -3.751011, -73.243885),
    (5, N'carlos.presentacion@conectaservicios.invalid',
     N'Amazonía Técnica — Demo', N'Iquitos Tacna',
     N'Calle Tacna 340, Iquitos', -3.743774, -73.253100),
    (6, N'rosa.presentacion@conectaservicios.invalid',
     N'Estilo Iquitos — Demo', N'Iquitos Centro',
     N'Jirón Próspero 160, Iquitos', -3.746602, -73.242006),
    (7, N'rosa.presentacion@conectaservicios.invalid',
     N'Estilo Iquitos — Demo', N'Iquitos Tacna',
     N'Calle Tacna 360, Iquitos', -3.738591, -73.241277);

DECLARE @Destino TABLE (
    Orden int PRIMARY KEY,
    DireccionId int NOT NULL UNIQUE
);
DECLARE @orden int = 1, @actualizadas int = 0;

BEGIN TRY
    BEGIN TRANSACTION;

    INSERT @Destino (Orden, DireccionId)
    SELECT p.Orden, d.DireccionId
    FROM @Propuesta p
    JOIN dbo.Cuenta c ON c.Correo = p.Titular
    JOIN dbo.Negocio n ON n.PrestadorId = c.CuentaId
                      AND n.NombreComercial = p.Negocio
    JOIN dbo.Sede s ON s.NegocioId = n.NegocioId AND s.Nombre = p.Sede
    JOIN dbo.Direccion d WITH (UPDLOCK) ON d.DireccionId = s.DireccionId
                                     AND d.Linea = p.Linea
    WHERE d.DistritoId = '160101' AND d.CuentaId IS NULL;

    IF @@ROWCOUNT <> 7
        THROW 51011, N'No se encontraron las siete sedes exactas del seed.', 1;

    WHILE @orden <= 7
    BEGIN
        UPDATE d
        SET Latitud = p.Latitud, Longitud = p.Longitud
        FROM dbo.Direccion d
        JOIN @Destino t ON t.DireccionId = d.DireccionId
        JOIN @Propuesta p ON p.Orden = t.Orden
        WHERE t.Orden = @orden
          AND (d.Latitud IS NULL OR d.Longitud IS NULL
               OR d.Latitud <> p.Latitud OR d.Longitud <> p.Longitud);

        SET @actualizadas = @actualizadas + @@ROWCOUNT;
        SET @orden += 1;
    END;

    COMMIT TRANSACTION;

    SELECT @actualizadas AS DireccionesActualizadas;
    SELECT p.Negocio, p.Sede, d.Linea, d.Latitud, d.Longitud
    FROM @Propuesta p
    JOIN @Destino t ON t.Orden = p.Orden
    JOIN dbo.Direccion d ON d.DireccionId = t.DireccionId
    ORDER BY p.Orden;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
