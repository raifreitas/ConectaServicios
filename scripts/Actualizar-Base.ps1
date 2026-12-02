[CmdletBinding()]
param(
    [string] $Servidor = 'localhost',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,100}$')]
    [string] $Nombre = 'ConectaServicios_Demo',
    [ValidateRange(1, 2147483647)]
    [int[]] $Prestadores018Revisados = @()
)

$ErrorActionPreference='Stop'
$sqlcmd=(Get-Command sqlcmd -ErrorAction Stop).Source
$options=@('-S',$Servidor,'-E','-C','-I','-b','-l','10','-f','65001')
$consultaPendiente=@'
SET NOCOUNT ON;
SELECT CASE
    WHEN NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.SolicitudesPrestador.v1') THEN '018'
    WHEN NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Ciclo.v1') THEN '005'
    WHEN NOT EXISTS (SELECT 1 FROM sys.check_constraints
         WHERE parent_object_id=OBJECT_ID(N'dbo.Cuenta') AND name=N'CK_Cuenta_ContrasenaHash_NoVacio'
           AND is_disabled=0 AND is_not_trusted=0) THEN '007'
    WHEN NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Empleados.v1') THEN '008'
    WHEN COL_LENGTH('dbo.ReservaProducto','ModalidadEntrega') IS NULL THEN '009'
    WHEN OBJECT_ID(N'dbo.Imagen',N'U') IS NULL THEN '010'
    WHEN NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.Imagen')
        AND name=N'CK_Imagen_Tipo' AND definition LIKE N'%''NEGOCIO''%' AND is_disabled=0 AND is_not_trusted=0) THEN '014'
    WHEN COL_LENGTH(N'dbo.Producto', N'ArticuloId') IS NULL THEN '019'
    ELSE '' END;
'@
$pendiente=& $sqlcmd @options -d $Nombre -h -1 -W -Q $consultaPendiente
if ($LASTEXITCODE -ne 0) { throw 'No se pudo consultar la base.' }
$version=($pendiente -join '').Trim()
if ($version -eq '018' -and $Prestadores018Revisados.Count -eq 0) {
    $existentes = & $sqlcmd @options -d $Nombre -h -1 -W -Q 'SET NOCOUNT ON; SELECT COUNT(*) FROM dbo.Prestador;'
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo consultar el inventario para la migración 018.' }
    if (($existentes -join '').Trim() -ne '0') { throw 'Revise el inventario de Prestador antes de pasar -Prestadores018Revisados.' }
}
if ($version) {
    $sufijo=Get-Date -Format 'yyyyMMdd_HHmmss_fff'
    $backupSql=@"
SET NOCOUNT ON;
DECLARE @folder nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));
IF @folder IS NULL THROW 51005,N'No se encuentra la carpeta de respaldo de SQL Server.',1;
DECLARE @archivo nvarchar(4000)=@folder+CASE WHEN RIGHT(@folder,1) IN ('\','/') THEN '' ELSE '\' END+N'${Nombre}_pre${version}_${sufijo}.bak';
BACKUP DATABASE [$Nombre] TO DISK=@archivo WITH COPY_ONLY,CHECKSUM;
RESTORE VERIFYONLY FROM DISK=@archivo WITH CHECKSUM;
SELECT @archivo AS Respaldo;
"@
    & $sqlcmd @options -d master -W -Q $backupSql
    if ($LASTEXITCODE -ne 0) { throw 'Falló el respaldo o su verificación; no se aplica la migración.' }
}
$databaseFolder=Join-Path (Split-Path $PSScriptRoot -Parent) 'database'
foreach ($migration in @('005_ciclo_completo.sql','007_cuenta_hash_no_vacio.sql','008_empleados_negocio.sql','009_entrega_productos.sql','010_imagenes.sql','014_imagen_negocio.sql','016_notificaciones_compra.sql','017_aceptaciones_cuenta.sql')) {
    & $sqlcmd @options -d $Nombre -i (Join-Path $databaseFolder $migration)
    if ($LASTEXITCODE -ne 0) { throw "Falló $migration. Revise el mensaje de SQL Server." }
}
$script018 = Join-Path $databaseFolder '018_solicitudes_prestador.sql'
$preparar018 = 'CREATE TABLE #Prestadores018Revisados (CuentaId int NOT NULL PRIMARY KEY);'
if ($Prestadores018Revisados.Count -gt 0) {
    $ids = ($Prestadores018Revisados | Sort-Object -Unique | ForEach-Object { "($_)" }) -join ','
    $preparar018 += " INSERT #Prestadores018Revisados (CuentaId) VALUES $ids;"
}
@($preparar018, 'GO', ":r `"$script018`"") | & $sqlcmd @options -d $Nombre
if ($LASTEXITCODE -ne 0) { throw 'Falló la migración 018. Revise el mensaje de SQL Server.' }
& $sqlcmd @options -d $Nombre -i (Join-Path $databaseFolder '019_articulos_catalogo.sql')
if ($LASTEXITCODE -ne 0) { throw 'Falló la migración 019. Revise el mensaje de SQL Server.' }
$comprobar=@'
SET NOCOUNT ON;
DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Empleados.v1')
   OR OBJECT_ID(N'dbo.EmpleadoNegocio',N'U') IS NULL
   OR OBJECT_ID(N'dbo.HistorialEmpleadoNegocio',N'U') IS NULL
    THROW 51005,N'El esquema de empleados no quedó aplicado.',1;
IF OBJECT_ID(N'dbo.Imagen',N'U') IS NULL
    THROW 51005,N'La tabla de imágenes no quedó aplicada.',1;
SELECT name,CONVERT(int,value) AS Aplicada FROM sys.extended_properties
WHERE class=0 AND name IN (N'ConectaServicios.Ciclo.v1',N'ConectaServicios.Empleados.v1',N'ConectaServicios.SolicitudesPrestador.v1');
SELECT name,is_disabled,is_not_trusted FROM sys.check_constraints
WHERE parent_object_id=OBJECT_ID(N'dbo.Cuenta') AND name=N'CK_Cuenta_ContrasenaHash_NoVacio';
'@
& $sqlcmd @options -d $Nombre -Q $comprobar
if ($LASTEXITCODE -ne 0) { throw 'Falló la comprobación posterior.' }
Write-Host "Base $Nombre actualizada conservando los datos existentes."
