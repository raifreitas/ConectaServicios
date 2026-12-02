[CmdletBinding()]
param(
    [string] $Servidor = 'localhost',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,100}$')]
    [string] $Nombre = 'ConectaServicios_Demo'
)

$ErrorActionPreference = 'Stop'
$sqlcmd = (Get-Command sqlcmd -ErrorAction Stop).Source
$common = @('-S', $Servidor, '-E', '-C', '-I', '-b', '-l', '10', '-f', '65001')
$databaseFolder = Join-Path (Split-Path $PSScriptRoot -Parent) 'database'

function Read-Scalar([string] $database, [string] $query) {
    $row = & $sqlcmd @common -d $database -h -1 -W -Q "SET NOCOUNT ON; $query"
    if ($LASTEXITCODE -ne 0) { throw "Error de SQL Server en $database. $row" }
    return ($row -join '').Trim()
}

function Invoke-Script([string] $name) {
    $file = Join-Path $databaseFolder $name
    & $sqlcmd @common -d $Nombre -i $file
    if ($LASTEXITCODE -ne 0) { throw "Falló $name en $Nombre." }
}

# La marca distingue las demos creadas aquí de una base del usuario con igual nombre.
$exists = Read-Scalar 'master' "SELECT CASE WHEN DB_ID(N'$Nombre') IS NULL THEN 0 ELSE 1 END"
if ($exists -eq '0') {
    & $sqlcmd @common -d master -Q "CREATE DATABASE [$Nombre]"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo crear $Nombre." }
    & $sqlcmd @common -d $Nombre -Q "EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.Demo', @value=N'1'"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo identificar la base de demostración." }
}
$managed = Read-Scalar $Nombre "SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Demo' AND CONVERT(nvarchar(10),value)=N'1'"
if ($managed -ne '1') { throw "$Nombre ya existe y contiene una base ajena a este instalador. Elige otro nombre para la demo." }

$tableCount = Read-Scalar $Nombre 'SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0'
if ($tableCount -eq '0') {
    & $sqlcmd @common -d master -Q "ALTER DATABASE [$Nombre] SET COMPATIBILITY_LEVEL = 160"
    if ($LASTEXITCODE -ne 0) { throw 'Se requiere un motor compatible con SQL Server 2022 para esta demo.' }
    Invoke-Script '001_baseline.sql'
}
$integridad = Read-Scalar $Nombre "SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Integridad.v1'"
if ($integridad -eq '0') { Invoke-Script '002_integridad.sql' }
Invoke-Script '004_3fn.sql'
Invoke-Script '005_ciclo_completo.sql'
Invoke-Script '007_cuenta_hash_no_vacio.sql'
Invoke-Script '008_empleados_negocio.sql'
Invoke-Script '009_entrega_productos.sql'
Invoke-Script '010_imagenes.sql'
Invoke-Script '014_imagen_negocio.sql'
Invoke-Script '016_notificaciones_compra.sql'
Invoke-Script '017_aceptaciones_cuenta.sql'
Invoke-Script '018_solicitudes_prestador.sql'
Invoke-Script '019_articulos_catalogo.sql'
Invoke-Script '003_demo.sql'
Write-Host "Demo disponible en $Servidor, base $Nombre."
