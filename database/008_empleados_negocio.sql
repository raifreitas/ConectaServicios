:ON ERROR EXIT
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.Empleados.v1',@LockMode='Exclusive',@LockOwner='Transaction';
IF @lock<0 THROW 51005,N'No se pudo bloquear la migración 008.',1;
IF NOT EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Ciclo.v1')
    THROW 51005,N'Primero aplique la migración 005.',1;
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.Cuenta')
    AND name=N'CK_Cuenta_ContrasenaHash_NoVacio' AND is_disabled=0 AND is_not_trusted=0)
    THROW 51005,N'Primero aplique y valide la migración 007.',1;
IF EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Empleados.v1')
BEGIN
    IF OBJECT_ID(N'dbo.EmpleadoNegocio',N'U') IS NULL OR OBJECT_ID(N'dbo.HistorialEmpleadoNegocio',N'U') IS NULL
        THROW 51005,N'El esquema de empleados está incompleto.',1;
    COMMIT;
    RETURN;
END;
CREATE TABLE dbo.EmpleadoNegocio(
    NegocioId int NOT NULL CONSTRAINT FK_EmpleadoNegocio_Negocio REFERENCES dbo.Negocio(NegocioId),
    CuentaId int NOT NULL CONSTRAINT FK_EmpleadoNegocio_Cuenta REFERENCES dbo.Cuenta(CuentaId),
    Rol varchar(13) NOT NULL,
    Activo bit NOT NULL CONSTRAINT DF_EmpleadoNegocio_Activo DEFAULT(1),
    FechaAltaUtc datetime2(0) NOT NULL CONSTRAINT DF_EmpleadoNegocio_Fecha DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT PK_EmpleadoNegocio PRIMARY KEY(NegocioId,CuentaId),
    CONSTRAINT CK_EmpleadoNegocio_Rol CHECK(Rol IN ('RECEPCIONISTA','PEDIDOS','ENCARGADO'))
);
CREATE INDEX IX_EmpleadoNegocio_Cuenta ON dbo.EmpleadoNegocio(CuentaId,Activo) INCLUDE(Rol);
CREATE TABLE dbo.HistorialEmpleadoNegocio(
    HistorialId int IDENTITY NOT NULL CONSTRAINT PK_HistorialEmpleadoNegocio PRIMARY KEY,
    NegocioId int NOT NULL,
    EmpleadoId int NOT NULL,
    ActorId int NOT NULL CONSTRAINT FK_HistorialEmpleadoNegocio_Actor REFERENCES dbo.Cuenta(CuentaId),
    Rol varchar(13) NOT NULL,
    Activo bit NOT NULL,
    FechaCambioUtc datetime2(0) NOT NULL CONSTRAINT DF_HistorialEmpleadoNegocio_Fecha DEFAULT(SYSUTCDATETIME()),
    CONSTRAINT FK_HistorialEmpleadoNegocio_Empleado FOREIGN KEY(NegocioId,EmpleadoId) REFERENCES dbo.EmpleadoNegocio(NegocioId,CuentaId),
    CONSTRAINT CK_HistorialEmpleadoNegocio_Rol CHECK(Rol IN ('RECEPCIONISTA','PEDIDOS','ENCARGADO'))
);
CREATE INDEX IX_HistorialEmpleadoNegocio_Negocio ON dbo.HistorialEmpleadoNegocio(NegocioId,HistorialId);
EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.Empleados.v1',@value=1;
COMMIT;
PRINT N'Migración 008 aplicada. No se asignaron empleados ni permisos automáticamente.';
