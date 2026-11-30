:ON ERROR EXIT
-- Migración en una sola transacción. Ejecutar con sqlcmd -b -d BASE.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET QUOTED_IDENTIFIER ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
IF DB_ID() <= 4 THROW 51000, N'Seleccione la base de ConectaServicios.', 1;
BEGIN TRANSACTION;
DECLARE @resultado int;
EXEC @resultado = sys.sp_getapplock @Resource = N'ConectaServicios.Migracion', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
IF @resultado < 0 THROW 51000, N'Otra sesión está migrando la base.', 1;
IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'ConectaServicios.Integridad.v1')
BEGIN
    COMMIT;
    PRINT N'Migración ya aplicada.';
    SET NOEXEC ON;
END;
GO
IF EXISTS (
    SELECT 1 FROM (VALUES ('Administrador'), ('Categoria'), ('Cliente'), ('ComprobanteTributario'),
        ('Cuenta'), ('Departamento'), ('Direccion'), ('Distrito'), ('EstadoReserva'), ('HistorialEstadoReserva'),
        ('Horario'), ('Negocio'), ('Pago'), ('Prestador'), ('Producto'), ('Profesional'),
        ('ProfesionalServicio'), ('Provincia'), ('Reserva'), ('Sede'), ('Servicio'), ('Turno'), ('Valoracion')) t(Nombre)
    WHERE OBJECT_ID('dbo.' + t.Nombre, 'U') IS NULL
) THROW 51000, N'Faltan tablas del modelo físico original en el esquema dbo.', 1;
GO
-- Horario semanal en Perú, lunes = 1. La conversión usa las reglas de la zona de Lima.
CREATE OR ALTER VIEW dbo.TurnosFueraDeHorario AS
SELECT t.TurnoId, t.HorarioId
FROM dbo.Turno t
JOIN dbo.Horario h ON h.HorarioId = t.HorarioId
CROSS APPLY (SELECT
    CONVERT(datetime2, t.FechaHoraInicioUtc AT TIME ZONE 'UTC' AT TIME ZONE 'SA Pacific Standard Time') AS Inicio,
    CONVERT(datetime2, t.FechaHoraFinUtc AT TIME ZONE 'UTC' AT TIME ZONE 'SA Pacific Standard Time') AS Fin) local
WHERE CONVERT(date, local.Inicio) <> CONVERT(date, local.Fin)
    OR CONVERT(date, local.Inicio) < h.VigenciaDesde OR CONVERT(date, local.Inicio) > h.VigenciaHasta
    OR ((DATEDIFF(day, '19000101', local.Inicio) % 7 + 7) % 7) + 1 <> h.DiaSemana
    OR CONVERT(time, local.Inicio) < h.HoraInicio OR CONVERT(time, local.Fin) > h.HoraFin;
GO
CREATE OR ALTER VIEW dbo.TurnosSolapados AS
SELECT t.TurnoId, otro.TurnoId AS OtroTurnoId
FROM dbo.Turno t
JOIN dbo.Horario h ON h.HorarioId = t.HorarioId
JOIN dbo.Horario h2 ON h2.ProfesionalId = h.ProfesionalId
JOIN dbo.Turno otro ON otro.HorarioId = h2.HorarioId AND otro.TurnoId <> t.TurnoId
WHERE otro.FechaHoraInicioUtc < t.FechaHoraFinUtc AND t.FechaHoraInicioUtc < otro.FechaHoraFinUtc;
GO
-- Las inconsistencias previas se muestran con sus claves. No se borran reservas ni comprobantes.
DECLARE @conflictos TABLE (Regla nvarchar(120), Id int);
INSERT @conflictos
SELECT N'Turno fuera del horario o vigencia (TurnoId)', TurnoId FROM dbo.TurnosFueraDeHorario
UNION ALL SELECT N'Turnos superpuestos (TurnoId)', TurnoId FROM dbo.TurnosSolapados
UNION ALL SELECT N'Profesional y sede de distintos negocios (HorarioId)', h.HorarioId FROM dbo.Horario h
JOIN dbo.Profesional p ON p.ProfesionalId = h.ProfesionalId JOIN dbo.Sede s ON s.SedeId = h.SedeId WHERE p.NegocioId <> s.NegocioId
UNION ALL SELECT N'Profesional y servicio de distintos negocios (ProfesionalId)', ps.ProfesionalId FROM dbo.ProfesionalServicio ps
JOIN dbo.Profesional p ON p.ProfesionalId = ps.ProfesionalId JOIN dbo.Servicio s ON s.ServicioId = ps.ServicioId WHERE p.NegocioId <> s.NegocioId
UNION ALL SELECT N'Dirección predeterminada ajena (CuentaId)', c.CuentaId FROM dbo.Cliente c
JOIN dbo.Direccion d ON d.DireccionId = c.DireccionPredeterminadaId WHERE d.CuentaId IS NULL OR d.CuentaId <> c.CuentaId
UNION ALL SELECT N'Revisar turno, duración, profesional o domicilio (ReservaId)', r.ReservaId FROM dbo.Reserva r
JOIN dbo.Servicio s ON s.ServicioId = r.ServicioId JOIN dbo.Turno t ON t.TurnoId = r.TurnoId
JOIN dbo.Horario h ON h.HorarioId = t.HorarioId LEFT JOIN dbo.Direccion d ON d.DireccionId = r.DireccionId
WHERE t.MotivoBloqueo IS NOT NULL OR DATEADD(minute, s.DuracionMinutos, t.FechaHoraInicioUtc) <> t.FechaHoraFinUtc
    OR NOT EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps WHERE ps.ProfesionalId = h.ProfesionalId AND ps.ServicioId = s.ServicioId)
    OR (r.Modalidad = 'DOMICILIO' AND (s.AdmiteDomicilio = 0 OR d.CuentaId IS NULL OR d.CuentaId <> r.ClienteId))
UNION ALL SELECT N'Comprobante sin pago aprobado o reembolsado (ComprobanteId)', c.ComprobanteId FROM dbo.ComprobanteTributario c
JOIN dbo.Pago p ON p.PagoId = c.PagoId WHERE p.Estado NOT IN ('APROBADO', 'REEMBOLSADO')
UNION ALL SELECT N'Fecha de cambio de estado de pago desconocida (PagoId)', PagoId FROM dbo.Pago WHERE Estado <> 'PENDIENTE' AND FechaEstadoUtc IS NULL;
IF EXISTS (SELECT 1 FROM @conflictos)
BEGIN
    SELECT DISTINCT Regla, Id FROM @conflictos ORDER BY Regla, Id;
    THROW 51000, N'Revise los registros señalados y reintente la migración. Se revierte el lote completo.', 1;
END;

ALTER TABLE dbo.Sede DROP CONSTRAINT UX_Sede_Principal;
CREATE UNIQUE INDEX UX_Sede_Principal ON dbo.Sede(NegocioId) WHERE EsPrincipal = 1;
ALTER TABLE dbo.Pago DROP CONSTRAINT UX_Pago_ReservaAprobado;
CREATE UNIQUE INDEX UX_Pago_ReservaAprobado ON dbo.Pago(ReservaId) WHERE Estado = 'APROBADO';
ALTER TABLE dbo.Profesional DROP CONSTRAINT UX_Profesional_Cuenta;
CREATE UNIQUE INDEX UX_Profesional_Cuenta ON dbo.Profesional(NegocioId,CuentaId) WHERE CuentaId IS NOT NULL;
ALTER TABLE dbo.Prestador DROP CONSTRAINT UX_Prestador_Ruc, UX_Prestador_Documento;
CREATE UNIQUE INDEX UX_Prestador_Ruc ON dbo.Prestador(Ruc) WHERE Ruc IS NOT NULL;
CREATE UNIQUE INDEX UX_Prestador_Documento ON dbo.Prestador(TipoDocumento,NumeroDocumento) WHERE NumeroDocumento IS NOT NULL;
ALTER TABLE dbo.Pago ADD CONSTRAINT CK_Pago_FechaEstadoInformada CHECK (Estado = 'PENDIENTE' OR FechaEstadoUtc IS NOT NULL);

CREATE UNIQUE INDEX UX_Direccion_Propietario ON dbo.Direccion(DireccionId, CuentaId);
ALTER TABLE dbo.Cliente ADD CONSTRAINT FK_Cliente_DireccionPropia FOREIGN KEY (DireccionPredeterminadaId, CuentaId)
    REFERENCES dbo.Direccion(DireccionId, CuentaId);
ALTER TABLE dbo.Reserva ADD CONSTRAINT FK_Reserva_DireccionPropia FOREIGN KEY (DireccionId, ClienteId)
    REFERENCES dbo.Direccion(DireccionId, CuentaId);

ALTER TABLE dbo.Producto ADD StockDisponible int NULL;
ALTER TABLE dbo.Administrador ADD AsignadoPorCuentaId int NULL CONSTRAINT FK_Administrador_Asignador REFERENCES dbo.Cuenta(CuentaId);
GO
ALTER TABLE dbo.Producto ADD CONSTRAINT CK_Producto_Stock CHECK (StockDisponible IS NULL OR (ControlaStock = 1 AND StockDisponible >= 0));

INSERT dbo.EstadoReserva(Codigo, Descripcion, EsFinal)
SELECT e.Codigo, e.Descripcion, e.EsFinal FROM (VALUES
    ('PENDIENTE', N'Pendiente', 0), ('CONFIRMADA', N'Confirmada', 0), ('ATENDIDA', N'Atendida', 1),
    ('CANCELADA', N'Cancelada', 1)) e(Codigo,Descripcion,EsFinal)
WHERE NOT EXISTS (SELECT 1 FROM dbo.EstadoReserva x WHERE x.Codigo = e.Codigo);
IF NOT EXISTS (SELECT 1 FROM dbo.Departamento WHERE DepartamentoId = '16')
    INSERT dbo.Departamento(DepartamentoId, Nombre) VALUES ('16', N'Loreto');
IF NOT EXISTS (SELECT 1 FROM dbo.Provincia WHERE ProvinciaId = '1601')
    INSERT dbo.Provincia(ProvinciaId, DepartamentoId, Nombre) VALUES ('1601', '16', N'Maynas');
IF NOT EXISTS (SELECT 1 FROM dbo.Distrito WHERE DistritoId = '160101')
    INSERT dbo.Distrito(DistritoId, ProvinciaId, Nombre) VALUES ('160101', '1601', N'Iquitos');

-- Solo documenta el estado observado al migrar. El pasado sin auditoría no se reconstruye.
INSERT dbo.HistorialEstadoReserva(ReservaId, Estado, Motivo)
SELECT r.ReservaId, r.Estado, N'Estado observado al migrar'
FROM dbo.Reserva r OUTER APPLY (SELECT TOP (1) h.Estado FROM dbo.HistorialEstadoReserva h WHERE h.ReservaId = r.ReservaId
    ORDER BY h.FechaCambioUtc DESC, h.HistorialId DESC) ultimo
WHERE ultimo.Estado IS NULL OR ultimo.Estado <> r.Estado;
GO
CREATE OR ALTER TRIGGER dbo.TR_Turno_Agenda ON dbo.Turno AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.TurnoId = i.TurnoId JOIN dbo.Reserva r WITH (HOLDLOCK) ON r.TurnoId = i.TurnoId
        WHERE i.HorarioId <> d.HorarioId OR i.FechaHoraInicioUtc <> d.FechaHoraInicioUtc OR i.FechaHoraFinUtc <> d.FechaHoraFinUtc OR i.MotivoBloqueo IS NOT NULL)
        THROW 51002, N'El turno ya tiene una reserva.', 1;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.TurnosFueraDeHorario f WITH (HOLDLOCK) ON f.TurnoId = i.TurnoId)
        THROW 51002, N'El turno está fuera del horario o vigencia del profesional.', 1;
    -- Bloqueos de rango hasta el COMMIT, incluso con READ_COMMITTED_SNAPSHOT.
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.TurnosSolapados s WITH (UPDLOCK,HOLDLOCK) ON s.TurnoId = i.TurnoId)
        THROW 51001, N'El profesional ya tiene un turno en este intervalo.', 1;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_Horario_Agenda ON dbo.Horario AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Sede s WITH (HOLDLOCK) ON s.SedeId=i.SedeId
        JOIN dbo.Profesional p WITH (HOLDLOCK) ON p.ProfesionalId=i.ProfesionalId WHERE s.NegocioId<>p.NegocioId)
        THROW 51002, N'La sede y el profesional deben pertenecer al mismo negocio.', 1;
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.HorarioId=i.HorarioId
        JOIN dbo.Turno t WITH (HOLDLOCK) ON t.HorarioId=i.HorarioId JOIN dbo.Reserva r WITH (HOLDLOCK) ON r.TurnoId=t.TurnoId
        WHERE i.ProfesionalId<>d.ProfesionalId OR i.SedeId<>d.SedeId)
        THROW 51002, N'Hay reservas vinculadas al profesional y la sede de este horario.', 1;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.TurnosFueraDeHorario f WITH (HOLDLOCK) ON f.HorarioId=i.HorarioId)
        THROW 51002, N'El cambio deja turnos fuera del horario.', 1;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Turno t ON t.HorarioId=i.HorarioId
        JOIN dbo.TurnosSolapados s WITH (UPDLOCK,HOLDLOCK) ON s.TurnoId=t.TurnoId)
        THROW 51001, N'El cambio superpone turnos del profesional.', 1;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_ProfesionalServicio_Negocio ON dbo.ProfesionalServicio AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Servicio s WITH (HOLDLOCK) ON s.ServicioId=i.ServicioId
        JOIN dbo.Profesional p WITH (HOLDLOCK) ON p.ProfesionalId=i.ProfesionalId WHERE p.NegocioId<>s.NegocioId)
        THROW 51002, N'El servicio y su profesional deben pertenecer al mismo negocio.', 1;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_Reserva_Registrar ON dbo.Reserva AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    -- Un cambio solo de estado conserva las condiciones comerciales históricas.
    IF UPDATE(TurnoId) OR UPDATE(ClienteId) OR UPDATE(ServicioId) OR UPDATE(DireccionId) OR UPDATE(Modalidad)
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
                OR s.Activo = 0 OR sede.Activa = 0 OR p.Activo = 0 OR n.Estado <> 'ACTIVO' OR c.Estado <> 'ACTIVA'
                OR s.NegocioId <> p.NegocioId OR sede.NegocioId <> p.NegocioId
                OR NOT EXISTS (SELECT 1 FROM dbo.ProfesionalServicio ps WITH (HOLDLOCK) WHERE ps.ServicioId=s.ServicioId AND ps.ProfesionalId=p.ProfesionalId)
                OR (i.Modalidad='DOMICILIO' AND s.AdmiteDomicilio=0))
            THROW 51002, N'El turno o servicio ya no está disponible para esta reserva.', 1;
    END;
    INSERT dbo.HistorialEstadoReserva(ReservaId, Estado, CuentaId)
    SELECT i.ReservaId, i.Estado,
        COALESCE(TRY_CONVERT(int,SESSION_CONTEXT(N'CuentaId')), CASE WHEN d.ReservaId IS NULL THEN i.ClienteId END)
    FROM inserted i LEFT JOIN deleted d ON d.ReservaId=i.ReservaId WHERE d.ReservaId IS NULL OR d.Estado<>i.Estado;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_Comprobante_PagoAprobado ON dbo.ComprobanteTributario AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i LEFT JOIN deleted d ON d.ComprobanteId=i.ComprobanteId
        JOIN dbo.Pago p WITH (UPDLOCK,HOLDLOCK) ON p.PagoId=i.PagoId
        WHERE (d.ComprobanteId IS NULL OR i.PagoId <> d.PagoId) AND p.Estado<>'APROBADO')
        THROW 51003, N'Solo se puede emitir un comprobante para un pago aprobado.', 1;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_Pago_Comprobante ON dbo.Pago AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.ComprobanteTributario c WITH (HOLDLOCK) ON c.PagoId=i.PagoId
        WHERE i.Estado NOT IN ('APROBADO','REEMBOLSADO'))
        THROW 51003, N'Un pago con comprobante solo puede mantenerse aprobado o reembolsarse.', 1;
END;
GO
EXEC sys.sp_addextendedproperty @name = N'ConectaServicios.Integridad.v1', @value = 1;
COMMIT;
PRINT N'Migración de integridad aplicada.';
GO
SET NOEXEC OFF;
SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
GO
