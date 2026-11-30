:ON ERROR EXIT
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.3FN', @LockMode='Exclusive', @LockOwner='Transaction';
IF @lock < 0 THROW 51004, N'No se obtuvo el bloqueo de migración.', 1;
IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.3FN.v1')
BEGIN
    COMMIT;
    RETURN;
END;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Integridad.v1')
    THROW 51004, N'Se requiere la migración 002.', 1;

EXEC(N'IF EXISTS (SELECT 1 FROM dbo.ComprobanteTributario WITH (TABLOCKX,HOLDLOCK)
    WHERE Serie NOT LIKE ''[BF][0-9][0-9][0-9]''
       OR TipoComprobante <> CASE LEFT(Serie,1) WHEN ''B'' THEN ''BOLETA'' ELSE ''FACTURA'' END)
    THROW 51004, N''Hay comprobantes cuyo tipo contradice su serie.'', 1;
IF EXISTS (SELECT 1 FROM dbo.Reserva r WITH (TABLOCKX,HOLDLOCK)
    LEFT JOIN dbo.Direccion d WITH (HOLDLOCK) ON d.DireccionId=r.DireccionId
    WHERE r.Modalidad <> CASE WHEN r.DireccionId IS NULL THEN ''EN_LOCAL'' ELSE ''DOMICILIO'' END
       OR (r.DireccionId IS NOT NULL AND (d.CuentaId IS NULL OR d.CuentaId<>r.ClienteId)))
    THROW 51004, N''Hay reservas con dirección o modalidad inconsistente.'', 1;');

CREATE TABLE dbo.ReservaDomicilio (
    ReservaId int NOT NULL CONSTRAINT PK_ReservaDomicilio PRIMARY KEY REFERENCES dbo.Reserva(ReservaId) ON DELETE CASCADE,
    DireccionId int NOT NULL REFERENCES dbo.Direccion(DireccionId)
);
CREATE INDEX IX_ReservaDomicilio_Direccion ON dbo.ReservaDomicilio(DireccionId);
EXEC(N'INSERT dbo.ReservaDomicilio(ReservaId,DireccionId)
SELECT ReservaId,DireccionId FROM dbo.Reserva WITH (TABLOCKX,HOLDLOCK) WHERE DireccionId IS NOT NULL;');
ALTER TABLE dbo.Reserva DROP CONSTRAINT CK_Reserva_Modalidad, CK_Reserva_Domicilio, DF_Reserva_Modalidad, FK_Reserva_Direccion, FK_Reserva_DireccionPropia;
ALTER TABLE dbo.Reserva DROP COLUMN Modalidad,DireccionId;
ALTER TABLE dbo.ComprobanteTributario DROP CONSTRAINT CK_Comprobante_Tipo, CK_Comprobante_Serie, CK_Comprobante_Factura, UQ_ComprobanteTributario_Numero;
ALTER TABLE dbo.ComprobanteTributario DROP COLUMN TipoComprobante;
ALTER TABLE dbo.ComprobanteTributario ADD TipoComprobante AS
    CONVERT(varchar(7), CASE LEFT(Serie,1) WHEN 'B' THEN 'BOLETA' WHEN 'F' THEN 'FACTURA' END);
ALTER TABLE dbo.ComprobanteTributario ADD
    CONSTRAINT CK_Comprobante_Serie CHECK (Serie LIKE '[BF][0-9][0-9][0-9]'),
    CONSTRAINT CK_Comprobante_Factura CHECK (LEFT(Serie,1)='B' OR ReceptorTipoDocumento='RUC'),
    CONSTRAINT UQ_ComprobanteTributario_Numero UNIQUE(EmisorRuc,Serie,Correlativo);

EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Reserva_Registrar ON dbo.Reserva AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    -- Un cambio solo de estado conserva las condiciones comerciales históricas.
    IF UPDATE(TurnoId) OR UPDATE(ClienteId) OR UPDATE(ServicioId)
    BEGIN
        IF EXISTS (SELECT 1 FROM inserted i
            JOIN dbo.Turno t WITH (UPDLOCK,HOLDLOCK) ON t.TurnoId=i.TurnoId
            JOIN dbo.Horario h WITH (HOLDLOCK) ON h.HorarioId=t.HorarioId
            JOIN dbo.Profesional p WITH (HOLDLOCK) ON p.ProfesionalId=h.ProfesionalId
            JOIN dbo.Servicio s WITH (HOLDLOCK) ON s.ServicioId=i.ServicioId
            JOIN dbo.Sede sede WITH (HOLDLOCK) ON sede.SedeId=h.SedeId
            JOIN dbo.Negocio n WITH (HOLDLOCK) ON n.NegocioId=s.NegocioId
            JOIN dbo.Cuenta c WITH (HOLDLOCK) ON c.CuentaId=i.ClienteId
            WHERE t.MotivoBloqueo IS NOT NULL OR t.FechaHoraInicioUtc <= SYSUTCDATETIME()
                OR DATEADD(minute,s.DuracionMinutos,t.FechaHoraInicioUtc) <> t.FechaHoraFinUtc
                OR s.Activo = 0 OR sede.Activa = 0 OR p.Activo = 0 OR n.Estado <> ''ACTIVO'' OR c.Estado <> ''ACTIVA''
                OR s.NegocioId <> p.NegocioId OR sede.NegocioId <> p.NegocioId
                OR NOT EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps WITH (HOLDLOCK) WHERE ps.ServicioId=s.ServicioId AND ps.ProfesionalId=p.ProfesionalId)
                OR EXISTS (SELECT 1 FROM dbo.ReservaDomicilio rd WITH (HOLDLOCK)
                    JOIN dbo.Direccion d WITH (HOLDLOCK) ON d.DireccionId=rd.DireccionId
                    WHERE rd.ReservaId=i.ReservaId AND (s.AdmiteDomicilio=0 OR d.CuentaId IS NULL OR d.CuentaId<>i.ClienteId)))
            THROW 51002, N''El turno o servicio ya no está disponible para esta reserva.'', 1;
    END;
    INSERT dbo.HistorialEstadoReserva(ReservaId, Estado, CuentaId)
    SELECT i.ReservaId, i.Estado,
        COALESCE(TRY_CONVERT(int,SESSION_CONTEXT(N''CuentaId'')), CASE WHEN d.ReservaId IS NULL THEN i.ClienteId END)
    FROM inserted i LEFT JOIN deleted d ON d.ReservaId=i.ReservaId WHERE d.ReservaId IS NULL OR d.Estado<>i.Estado;
END;');
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ReservaDomicilio_Validar ON dbo.ReservaDomicilio AFTER INSERT,UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i
        JOIN dbo.Reserva r WITH (UPDLOCK,HOLDLOCK) ON r.ReservaId=i.ReservaId
        JOIN dbo.Servicio s WITH (HOLDLOCK) ON s.ServicioId=r.ServicioId
        JOIN dbo.Direccion d WITH (HOLDLOCK) ON d.DireccionId=i.DireccionId
        WHERE s.AdmiteDomicilio=0 OR d.CuentaId IS NULL OR d.CuentaId<>r.ClienteId)
        THROW 51002, N''El servicio debe admitir domicilio y la dirección debe pertenecer al cliente.'', 1;
END;');
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Direccion_Reservas ON dbo.Direccion AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF UPDATE(CuentaId) AND EXISTS (SELECT 1 FROM inserted i
        JOIN dbo.ReservaDomicilio rd WITH (HOLDLOCK) ON rd.DireccionId=i.DireccionId
        JOIN dbo.Reserva r WITH (HOLDLOCK) ON r.ReservaId=rd.ReservaId
        WHERE i.CuentaId IS NULL OR i.CuentaId<>r.ClienteId)
        THROW 51002, N''Hay reservas domiciliarias de otro titular en esta dirección.'', 1;
END;');
EXEC(N'CREATE OR ALTER VIEW dbo.ReservaConModalidad AS
SELECT r.*, rd.DireccionId,
    CONVERT(varchar(9),CASE WHEN rd.ReservaId IS NULL THEN ''EN_LOCAL'' ELSE ''DOMICILIO'' END) AS Modalidad
FROM dbo.Reserva r LEFT JOIN dbo.ReservaDomicilio rd ON rd.ReservaId=r.ReservaId;');
EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.3FN.v1', @value=1;
COMMIT;
