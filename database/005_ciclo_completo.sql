:ON ERROR EXIT
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.CicloCompleto',@LockMode='Exclusive',@LockOwner='Transaction';
IF @lock<0 THROW 51005,N'No se pudo bloquear la migración.',1;
IF EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Ciclo.v1')
BEGIN COMMIT; RETURN; END;
IF NOT EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.3FN.v1')
    THROW 51005,N'Primero aplique 004_3fn.sql.',1;

INSERT dbo.EstadoReserva(Codigo,Descripcion,EsFinal) VALUES ('RECHAZADA',N'Rechazada por el prestador',1);
ALTER TABLE dbo.Reserva DROP CONSTRAINT UQ_Reserva_Turno;
CREATE UNIQUE INDEX UX_Reserva_TurnoOcupado ON dbo.Reserva(TurnoId) WHERE Estado IN ('PENDIENTE','CONFIRMADA','ATENDIDA');

CREATE TABLE dbo.ReservaProducto(
    ReservaProductoId int IDENTITY PRIMARY KEY,
    ClaveOperacion uniqueidentifier NOT NULL UNIQUE,
    ClienteId int NOT NULL REFERENCES dbo.Cliente(CuentaId),
    NegocioId int NOT NULL REFERENCES dbo.Negocio(NegocioId),
    Estado varchar(12) NOT NULL DEFAULT 'RESERVADA' CHECK(Estado IN ('RESERVADA','ENTREGADA','CANCELADA')),
    FechaReservaUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Version rowversion NOT NULL
);
CREATE INDEX IX_ReservaProducto_Cliente ON dbo.ReservaProducto(ClienteId,FechaReservaUtc);
CREATE TABLE dbo.DetalleReservaProducto(
    ReservaProductoId int NOT NULL REFERENCES dbo.ReservaProducto(ReservaProductoId),
    ProductoId int NOT NULL REFERENCES dbo.Producto(ProductoId),
    Cantidad int NOT NULL CHECK(Cantidad BETWEEN 1 AND 10000),
    PrecioUnitario decimal(10,2) NOT NULL CHECK(PrecioUnitario>0),
    StockDescontado bit NOT NULL,
    PRIMARY KEY(ReservaProductoId,ProductoId)
);
CREATE TABLE dbo.HistorialReservaProducto(
    HistorialId int IDENTITY PRIMARY KEY,
    ReservaProductoId int NOT NULL REFERENCES dbo.ReservaProducto(ReservaProductoId),
    Estado varchar(12) NOT NULL,
    CuentaId int NOT NULL REFERENCES dbo.Cuenta(CuentaId),
    Motivo nvarchar(200) NULL,
    FechaUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
ALTER TABLE dbo.Pago ALTER COLUMN ReservaId int NULL;
ALTER TABLE dbo.Pago ADD ReservaProductoId int NULL REFERENCES dbo.ReservaProducto(ReservaProductoId),
    ClaveOperacion uniqueidentifier NULL, Simulado bit NOT NULL CONSTRAINT DF_Pago_Simulado DEFAULT 0;
EXEC(N'ALTER TABLE dbo.Pago ADD CONSTRAINT CK_Pago_Origen CHECK(
    (ReservaId IS NOT NULL AND ReservaProductoId IS NULL) OR (ReservaId IS NULL AND ReservaProductoId IS NOT NULL));');
DROP INDEX UX_Pago_ReservaAprobado ON dbo.Pago;
CREATE UNIQUE INDEX UX_Pago_ReservaAprobado ON dbo.Pago(ReservaId) WHERE Estado='APROBADO' AND ReservaId IS NOT NULL;
EXEC(N'CREATE UNIQUE INDEX UX_Pago_ProductoAprobado ON dbo.Pago(ReservaProductoId) WHERE Estado=''APROBADO'' AND ReservaProductoId IS NOT NULL;');
EXEC(N'CREATE UNIQUE INDEX UX_Pago_Clave ON dbo.Pago(ClaveOperacion) WHERE ClaveOperacion IS NOT NULL;');
CREATE TABLE dbo.EventoPago(
    EventoId uniqueidentifier PRIMARY KEY,
    PagoId int NOT NULL REFERENCES dbo.Pago(PagoId),
    Resultado varchar(11) NOT NULL CHECK(Resultado IN ('APROBADO','RECHAZADO')),
    CuentaId int NOT NULL REFERENCES dbo.Cuenta(CuentaId),
    FechaUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE TABLE dbo.Reembolso(
    ReembolsoId int IDENTITY PRIMARY KEY,
    PagoId int NOT NULL UNIQUE REFERENCES dbo.Pago(PagoId),
    CuentaId int NOT NULL REFERENCES dbo.Cuenta(CuentaId),
    Monto decimal(10,2) NOT NULL CHECK(Monto>0),
    Motivo nvarchar(200) NOT NULL,
    FechaUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
ALTER TABLE dbo.ComprobanteTributario ADD Simulado bit NOT NULL CONSTRAINT DF_Comprobante_Simulado DEFAULT 0;

EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Valoracion_Atendida ON dbo.Valoracion AFTER INSERT,UPDATE AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted i JOIN dbo.Reserva r WITH(HOLDLOCK) ON r.ReservaId=i.ReservaId WHERE r.Estado<>''ATENDIDA'')
 THROW 51005,N''Solo se valora una reserva atendida.'',1;
END;');
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Turno_Agenda ON dbo.Turno AFTER INSERT, UPDATE AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted i JOIN deleted d ON d.TurnoId=i.TurnoId JOIN dbo.Reserva r WITH(HOLDLOCK) ON r.TurnoId=i.TurnoId
 WHERE i.HorarioId<>d.HorarioId OR i.FechaHoraInicioUtc<>d.FechaHoraInicioUtc OR i.FechaHoraFinUtc<>d.FechaHoraFinUtc
 OR (i.MotivoBloqueo IS NOT NULL AND r.Estado IN (''PENDIENTE'',''CONFIRMADA'',''ATENDIDA'')))
 THROW 51002,N''El turno tiene una reserva que impide modificarlo.'',1;
 IF EXISTS(SELECT 1 FROM inserted i JOIN dbo.TurnosFueraDeHorario f WITH(HOLDLOCK) ON f.TurnoId=i.TurnoId)
 THROW 51002,N''El turno está fuera del horario.'',1;
 IF EXISTS(SELECT 1 FROM inserted i JOIN dbo.TurnosSolapados s WITH(UPDLOCK,HOLDLOCK) ON s.TurnoId=i.TurnoId)
 THROW 51001,N''El profesional ya tiene un turno en este intervalo.'',1;
END;');

-- Conservar las validaciones del trigger instalado y añadir motivo al evento.
DECLARE @trigger nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.TR_Reserva_Registrar'));
IF @trigger IS NULL THROW 51005,N'Falta el trigger de reservas.',1;
SET @trigger=N'CREATE OR ALTER '+SUBSTRING(@trigger,CHARINDEX(N'TRIGGER',@trigger),LEN(@trigger));
SET @trigger=REPLACE(@trigger,N'HistorialEstadoReserva(ReservaId, Estado, CuentaId)',N'HistorialEstadoReserva(ReservaId, Estado, CuentaId, Motivo)');
SET @trigger=REPLACE(@trigger,N'CASE WHEN d.ReservaId IS NULL THEN i.ClienteId END)',
 N'CASE WHEN d.ReservaId IS NULL THEN i.ClienteId END), TRY_CONVERT(nvarchar(200),SESSION_CONTEXT(N''Motivo''))');
EXEC sys.sp_executesql @trigger;
EXEC sys.sp_refreshview N'dbo.ReservaConModalidad';
EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.Ciclo.v1',@value=1;
COMMIT;
