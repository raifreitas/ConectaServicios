:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @bloqueo int;
EXEC @bloqueo = sys.sp_getapplock @Resource=N'ConectaServicios.SolicitudesPrestador.v1',
    @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @bloqueo < 0 THROW 51018, N'No se obtuvo el bloqueo de la migración 018.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.SolicitudesPrestador.v1')
BEGIN
    ALTER TABLE dbo.Prestador ADD
        EstadoSolicitud varchar(9) NULL,
        FechaRevisionUtc datetime2(7) NULL,
        AdministradorRevisionId int NULL,
        MotivoRevision nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.SolicitudesPrestador.v1')
BEGIN
    -- El despliegue con datos debe aportar los CuentaId del inventario revisado en esta sesión.
    IF OBJECT_ID(N'tempdb..#Prestadores018Revisados') IS NOT NULL
        EXEC sys.sp_executesql N'
            IF EXISTS (SELECT CuentaId FROM dbo.Prestador EXCEPT SELECT CuentaId FROM #Prestadores018Revisados)
               OR EXISTS (SELECT CuentaId FROM #Prestadores018Revisados EXCEPT SELECT CuentaId FROM dbo.Prestador)
                THROW 51018, N''El inventario de Prestador cambió. Revíselo antes de continuar.'', 1;';
    ELSE IF EXISTS (SELECT 1 FROM dbo.Prestador)
        THROW 51018, N'Se requiere el inventario revisado antes de aprobar los perfiles existentes.', 1;

    IF EXISTS (SELECT 1 FROM dbo.Prestador)
        UPDATE dbo.Prestador SET EstadoSolicitud='APROBADO' WHERE EstadoSolicitud IS NULL;

    ALTER TABLE dbo.Prestador ALTER COLUMN EstadoSolicitud varchar(9) NOT NULL;
    ALTER TABLE dbo.Prestador ADD CONSTRAINT DF_Prestador_EstadoSolicitud DEFAULT 'PENDIENTE' FOR EstadoSolicitud;
    ALTER TABLE dbo.Prestador WITH CHECK ADD
        CONSTRAINT FK_Prestador_AdministradorRevision FOREIGN KEY (AdministradorRevisionId) REFERENCES dbo.Cuenta(CuentaId),
        CONSTRAINT CK_Prestador_EstadoSolicitud CHECK (
            (EstadoSolicitud='PENDIENTE' AND FechaRevisionUtc IS NULL AND AdministradorRevisionId IS NULL AND MotivoRevision IS NULL)
            OR (EstadoSolicitud='APROBADO' AND MotivoRevision IS NULL AND
                ((FechaRevisionUtc IS NULL AND AdministradorRevisionId IS NULL)
                 OR (FechaRevisionUtc IS NOT NULL AND AdministradorRevisionId IS NOT NULL)))
            OR (EstadoSolicitud='RECHAZADO' AND FechaRevisionUtc IS NOT NULL AND AdministradorRevisionId IS NOT NULL
                AND MotivoRevision IS NOT NULL AND LEN(LTRIM(RTRIM(MotivoRevision))) > 0)
        );
    EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.SolicitudesPrestador.v1', @value=1;
END;
COMMIT;
