[CmdletBinding()]
param([string] $Servidor = 'localhost', [string] $Nombre = 'ConectaServicios_Demo')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$centro = 'Centro Bienestar Iquitos'
$bienestar = 'Bienestar del Amazonas — Demo'
$tecnica = 'Amazonía Técnica — Demo'
$estilo = 'Estilo Iquitos — Demo'

# Catálogo de 003, 006, 011 y 013. Cada ficha se identifica por negocio y nombre.
$items = @(
    @('SERVICIO', $centro, 'Consulta de fisioterapia', 'demo-iquitos/servicio-01-consulta-fisioterapia.jpg'),
    @('SERVICIO', $centro, 'Sesión de movilidad', 'demo-iquitos/servicio-02-sesion-movilidad.jpg'),
    @('SERVICIO', $centro, 'Evaluación postural', 'servicio-evaluacion-postural.jpg'),
    @('SERVICIO', $centro, 'Estiramiento guiado', 'servicio-estiramiento-guiado.jpg'),
    @('SERVICIO', $centro, 'Masaje de relajación', 'servicio-masaje-relajacion.jpg'),
    @('PRODUCTO', $centro, 'Banda elástica de resistencia', 'producto-banda-elastica.jpg'),
    @('PRODUCTO', $centro, 'Rodillo de masaje muscular', 'producto-rodillo-masaje.jpg'),
    @('PRODUCTO', $centro, 'Pelota de movilidad', 'producto-pelota-movilidad.jpg'),
    @('SERVICIO', $bienestar, 'Evaluación de movilidad', 'demo-iquitos/servicio-03-evaluacion-movilidad.jpg'),
    @('SERVICIO', $bienestar, 'Sesión de estiramientos', 'demo-iquitos/servicio-04-sesion-estiramientos.jpg'),
    @('SERVICIO', $bienestar, 'Entrega programada de agua', 'demo-iquitos/servicio-09-entrega-agua.jpg'),
    @('PRODUCTO', $bienestar, 'Banda elástica de ejercicio', 'demo-iquitos/producto-01-banda-elastica-ejercicio.jpg'),
    @('PRODUCTO', $bienestar, 'Pelota de masaje', 'demo-iquitos/producto-02-pelota-de-masaje.jpg'),
    @('PRODUCTO', $bienestar, 'Agua sin gas 500 ml', 'demo-iquitos/producto-07-agua-sin-gas.jpg'),
    @('SERVICIO', $tecnica, 'Diagnóstico de computadora', 'demo-iquitos/servicio-05-diagnostico-computadora.jpg'),
    @('SERVICIO', $tecnica, 'Configuración de red doméstica', 'demo-iquitos/servicio-06-configuracion-red-domestica.jpg'),
    @('PRODUCTO', $tecnica, 'Cable USB-C', 'demo-iquitos/producto-03-cable-usb-c.jpg'),
    @('PRODUCTO', $tecnica, 'Mouse óptico', 'demo-iquitos/producto-04-mouse-optico.jpg'),
    @('PRODUCTO', $tecnica, 'Agua mineral 1 L', 'demo-iquitos/producto-08-agua-mineral.jpg'),
    @('SERVICIO', $estilo, 'Corte de cabello', 'demo-iquitos/servicio-07-corte-de-cabello.jpg'),
    @('SERVICIO', $estilo, 'Peinado básico', 'demo-iquitos/servicio-08-peinado-basico.jpg'),
    @('PRODUCTO', $estilo, 'Champú de uso diario', 'demo-iquitos/producto-05-champu-uso-diario.jpg'),
    @('PRODUCTO', $estilo, 'Peine de cuidado personal', 'demo-iquitos/producto-06-peine-cuidado-personal.jpg')
)
$connection = [System.Data.SqlClient.SqlConnection]::new("Server=$Servidor;Database=$Nombre;Integrated Security=True;TrustServerCertificate=True")
$insertadas = 0
try {
    $connection.Open()
    $guard = $connection.CreateCommand()
    try {
        $guard.CommandText = "SELECT COUNT(*) FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Demo' AND TRY_CONVERT(int,value)=1"
        if ($guard.ExecuteScalar() -ne 1) { throw "$Nombre no tiene la marca de base de demostración." }
    }
    finally { $guard.Dispose() }

    $transaction = $connection.BeginTransaction()
    try {
        foreach ($item in $items) {
            $tipo, $negocio, $nombreFicha, $archivo = $item
            $path = Join-Path (Join-Path $root 'assets/catalogo') $archivo
            $bytes = [System.IO.File]::ReadAllBytes($path)
            if ($bytes.Length -lt 3 -or $bytes.Length -gt 2097152 -or
                $bytes[0] -ne 255 -or $bytes[1] -ne 216 -or $bytes[2] -ne 255) {
                throw "Se necesita un JPEG válido de hasta 2 MB para $nombreFicha."
            }

            $table = if ($tipo -eq 'SERVICIO') { 'Servicio' } else { 'Producto' }
            $command = $connection.CreateCommand()
            try {
                $command.Transaction = $transaction
                $command.CommandText = @"
DECLARE @id int, @cantidad int;
SELECT @id = MIN(x.${table}Id), @cantidad = COUNT(*)
FROM dbo.$table AS x
JOIN dbo.Negocio AS n ON n.NegocioId = x.NegocioId
WHERE x.Nombre = @nombre AND n.NombreComercial = @negocio;

IF @cantidad <> 1
    THROW 50000, 'Se esperaba exactamente una ficha de demostración para este negocio.', 1;

INSERT dbo.Imagen (Tipo, EntidadId, Mime, Contenido)
SELECT @tipo, @id, 'image/jpeg', @bytes
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Imagen WITH (UPDLOCK, HOLDLOCK)
    WHERE Tipo = @tipo AND EntidadId = @id
);
SELECT @@ROWCOUNT;
"@
                $command.Parameters.Add('@tipo', [System.Data.SqlDbType]::VarChar, 10).Value = $tipo
                $command.Parameters.Add('@nombre', [System.Data.SqlDbType]::NVarChar, 200).Value = $nombreFicha
                $command.Parameters.Add('@negocio', [System.Data.SqlDbType]::NVarChar, 200).Value = $negocio
                $command.Parameters.Add('@bytes', [System.Data.SqlDbType]::VarBinary, -1).Value = $bytes
                $insertadas += [int]$command.ExecuteScalar()
            }
            catch { throw "No se pudo cargar la foto de «$nombreFicha» en «$negocio». $($_.Exception.Message)" }
            finally { $command.Dispose() }
        }
        $transaction.Commit()
    }
    finally { $transaction.Dispose() }
}
finally { $connection.Dispose() }

[pscustomobject]@{
    Base = $Nombre
    Insertadas = $insertadas
    Conservadas = $items.Count - $insertadas
}
