:ON ERROR EXIT
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.CuentaHashNoVacio',@LockMode='Exclusive',@LockOwner='Transaction';
IF @lock<0 THROW 51005,N'No se pudo bloquear la migración 007.',1;

IF NOT EXISTS(SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Ciclo.v1')
    THROW 51005,N'Primero aplique 005_ciclo_completo.sql.',1;

DECLARE @cuenta int=OBJECT_ID(N'dbo.Cuenta',N'U');
DECLARE @constraint int, @disabled bit, @untrusted bit;
SELECT @constraint=object_id,@disabled=is_disabled,@untrusted=is_not_trusted
FROM sys.check_constraints
WHERE parent_object_id=@cuenta AND name=N'CK_Cuenta_ContrasenaHash_NoVacio';

IF @constraint IS NOT NULL AND @disabled=0 AND @untrusted=0
BEGIN
    COMMIT;
    RETURN;
END;

IF EXISTS (SELECT 1 FROM dbo.Cuenta WHERE LEN(ContrasenaHash)=0)
    THROW 51005,N'Hay cuentas con hash de contraseña vacío. Revise esos registros antes de aplicar la migración 007.',1;

IF @constraint IS NULL
    ALTER TABLE dbo.Cuenta WITH CHECK
        ADD CONSTRAINT CK_Cuenta_ContrasenaHash_NoVacio CHECK (LEN(ContrasenaHash)>0);
ELSE
    ALTER TABLE dbo.Cuenta WITH CHECK CHECK CONSTRAINT CK_Cuenta_ContrasenaHash_NoVacio;

COMMIT;
PRINT N'Migración 007 aplicada. La restricción del hash está habilitada y validada.';
