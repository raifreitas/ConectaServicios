:ON ERROR EXIT
-- Datos ficticios exclusivos de una base marcada por scripts/Preparar-Demo.ps1.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'ConectaServicios.Demo' AND CONVERT(nvarchar(10), value) = N'1')
    THROW 51000, N'Seleccione una base de demostración creada con Preparar-Demo.ps1.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'ConectaServicios.Integridad.v1')
    THROW 51000, N'Primero ejecute 002_integridad.sql.', 1;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock = sys.sp_getapplock @Resource = N'ConectaServicios.DatosDemo', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
IF @lock < 0 THROW 51000, N'Otra sesión prepara los datos de demostración.', 1;

DECLARE @cuenta int, @negocio int, @sede int, @direccion int, @profesional int, @categoria int;
SELECT @cuenta = CuentaId FROM dbo.Cuenta WHERE Correo = N'prestador.demo@conectaservicios.invalid';
IF @cuenta IS NULL
BEGIN
    -- Cuenta de catálogo sin acceso de cliente ni contraseña pública.
    INSERT dbo.Cuenta(Correo, ContrasenaHash, Nombres, ApellidoPaterno)
        VALUES (N'prestador.demo@conectaservicios.invalid', '////', N'Lucía', N'Mendoza');
    SET @cuenta = SCOPE_IDENTITY();
END;
IF NOT EXISTS (SELECT 1 FROM dbo.Prestador WHERE CuentaId = @cuenta)
    INSERT dbo.Prestador(CuentaId, TipoPrestador, TipoDocumento, NumeroDocumento, EstadoSolicitud)
        VALUES (@cuenta, 'INDEPENDIENTE', 'DNI', '00016010', 'APROBADO');
SELECT @negocio = NegocioId FROM dbo.Negocio WHERE PrestadorId = @cuenta AND NombreComercial = N'Centro Bienestar Iquitos';
IF @negocio IS NULL
BEGIN
    INSERT dbo.Negocio(PrestadorId, NombreComercial, Descripcion) VALUES (@cuenta, N'Centro Bienestar Iquitos', N'Atención de fisioterapia y bienestar. Negocio de demostración.');
    SET @negocio = SCOPE_IDENTITY();
END;
SELECT @sede = SedeId FROM dbo.Sede WHERE NegocioId = @negocio AND Nombre = N'Iquitos Centro';
IF @sede IS NULL
BEGIN
    INSERT dbo.Direccion(DistritoId, Linea) VALUES ('160101', N'Calle de demostración 120');
    SET @direccion = SCOPE_IDENTITY();
    INSERT dbo.Sede(NegocioId, DireccionId, Nombre, EsPrincipal) VALUES (@negocio, @direccion, N'Iquitos Centro', 1);
    SET @sede = SCOPE_IDENTITY();
END;
SELECT @categoria = CategoriaId FROM dbo.Categoria WHERE Nombre = N'Salud y bienestar';
IF @categoria IS NULL
BEGIN
    INSERT dbo.Categoria(Nombre, Ambito) VALUES (N'Salud y bienestar', 'SERVICIO');
    SET @categoria = SCOPE_IDENTITY();
END;
SELECT @profesional = ProfesionalId FROM dbo.Profesional WHERE NegocioId = @negocio AND CuentaId = @cuenta;
IF @profesional IS NULL
BEGIN
    INSERT dbo.Profesional(NegocioId, CuentaId) VALUES (@negocio, @cuenta);
    SET @profesional = SCOPE_IDENTITY();
END;
DECLARE @servicios TABLE (Nombre nvarchar(120), Descripcion nvarchar(500), Precio decimal(10,2));
INSERT @servicios VALUES
    (N'Consulta de fisioterapia', N'Evaluación individual con un profesional en la sede de Iquitos.', 75),
    (N'Sesión de movilidad', N'Sesión individual de movilidad y estiramientos en el local.', 55);
INSERT dbo.Servicio(NegocioId, CategoriaId, Nombre, Descripcion, DuracionMinutos, Precio)
SELECT @negocio, @categoria, x.Nombre, x.Descripcion, 30, x.Precio FROM @servicios x
WHERE NOT EXISTS (SELECT 1 FROM dbo.Servicio s WHERE s.NegocioId = @negocio AND s.Nombre = x.Nombre);
INSERT dbo.ProfesionalServicio(ProfesionalId, ServicioId)
SELECT @profesional, s.ServicioId FROM dbo.Servicio s JOIN @servicios x ON s.Nombre = x.Nombre
WHERE s.NegocioId = @negocio AND NOT EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps WHERE ps.ProfesionalId = @profesional AND ps.ServicioId = s.ServicioId);

DECLARE @hoy date = CONVERT(date, SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'SA Pacific Standard Time');
DECLARE @dias TABLE (Dia int);
INSERT @dias VALUES (1),(2),(3),(4),(5),(6),(7);
INSERT dbo.Horario(ProfesionalId, SedeId, DiaSemana, HoraInicio, HoraFin, VigenciaDesde)
SELECT @profesional, @sede, d.Dia, '09:00', '12:00', @hoy FROM @dias d
WHERE NOT EXISTS (SELECT 1 FROM dbo.Horario h WHERE h.ProfesionalId = @profesional AND h.SedeId = @sede AND h.DiaSemana = d.Dia
    AND h.HoraInicio = '09:00' AND h.HoraFin = '12:00' AND h.VigenciaHasta IS NULL);
;WITH fechas AS (
    SELECT DATEADD(day, Dia, @hoy) AS Fecha FROM @dias
), candidatos AS (
    SELECT h.HorarioId, CONVERT(datetime2, DATEADD(minute, m.Minuto, CONVERT(datetime2, f.Fecha))
        AT TIME ZONE 'SA Pacific Standard Time' AT TIME ZONE 'UTC') AS Inicio
    FROM fechas f JOIN dbo.Horario h ON h.DiaSemana = DATEDIFF(day, '19000101', f.Fecha) % 7 + 1
    CROSS JOIN (VALUES (540),(570),(600),(630)) m(Minuto)
    WHERE h.ProfesionalId = @profesional AND h.SedeId = @sede AND h.HoraInicio = '09:00' AND h.HoraFin = '12:00'
        AND h.VigenciaDesde <= f.Fecha AND h.VigenciaHasta IS NULL
)
INSERT dbo.Turno(HorarioId, FechaHoraInicioUtc, FechaHoraFinUtc)
SELECT c.HorarioId, c.Inicio, DATEADD(minute,30,c.Inicio) FROM candidatos c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
    WHERE h.ProfesionalId = @profesional AND t.FechaHoraInicioUtc < DATEADD(minute,30,c.Inicio) AND t.FechaHoraFinUtc > c.Inicio);
COMMIT;
PRINT N'Catálogo de Iquitos preparado, con turnos para los siete días siguientes.';
GO
