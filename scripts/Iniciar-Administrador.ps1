[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateRange(1,2147483647)]
    [int] $CuentaId,
    [string] $Servidor = '.\SQLEXPRESS',
    [string] $Nombre = 'ConectaServicios_Demo'
)

$ErrorActionPreference = 'Stop'
$sqlcmd = (Get-Command sqlcmd -ErrorAction Stop).Source
# Operación local para el responsable de SQL Server. Las siguientes altas se realizan por la API.
$query = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.PrimerAdministrador',
    @LockMode='Exclusive', @LockOwner='Transaction';
IF @lock < 0 THROW 51020, N'No se obtuvo el bloqueo de inicialización.', 1;
IF EXISTS (SELECT 1 FROM dbo.Administrador WITH (UPDLOCK,HOLDLOCK))
    THROW 51020, N'Ya existe un administrador. Use el flujo autorizado de la API.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Cuenta WITH (UPDLOCK,HOLDLOCK) WHERE CuentaId=$CuentaId AND Estado='ACTIVA')
    THROW 51020, N'La cuenta debe existir y estar activa.', 1;
INSERT dbo.Administrador(CuentaId,AsignadoPorCuentaId) VALUES ($CuentaId,$CuentaId);
COMMIT;
PRINT N'Primer administrador asignado a la cuenta $CuentaId.';
"@
& $sqlcmd -S $Servidor -d $Nombre -E -C -I -b -l 10 -Q $query
if ($LASTEXITCODE -ne 0) { throw 'No se pudo asignar el primer administrador.' }
