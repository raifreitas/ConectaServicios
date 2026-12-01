:ON ERROR EXIT
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.Imagen', N'U') IS NULL
    THROW 51014, N'Aplica 010_imagenes.sql antes de 014.', 1;

BEGIN TRANSACTION;

DECLARE @bloqueo int;
EXEC @bloqueo = sys.sp_getapplock @Resource = N'ConectaServicios.ImagenNegocio.v1',
    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
IF @bloqueo < 0 THROW 51014, N'No se pudo bloquear la migración de imágenes.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Imagen')
    AND name = N'CK_Imagen_Tipo' AND definition LIKE N'%''NEGOCIO''%' AND is_disabled = 0 AND is_not_trusted = 0)
BEGIN
    ALTER TABLE dbo.Imagen DROP CONSTRAINT IF EXISTS CK_Imagen_Tipo;
    ALTER TABLE dbo.Imagen WITH CHECK ADD CONSTRAINT CK_Imagen_Tipo
        CHECK (Tipo IN ('PRODUCTO', 'SERVICIO', 'CUENTA', 'NEGOCIO'));
END;

COMMIT TRANSACTION;
SELECT name, is_disabled, is_not_trusted, definition
FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.Imagen') AND name = N'CK_Imagen_Tipo';
