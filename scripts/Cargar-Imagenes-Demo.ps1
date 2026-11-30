[CmdletBinding()]
param([string] $Servidor = 'localhost', [string] $Nombre = 'ConectaServicios_Demo')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$items = @(
    @('SERVICIO', 'Evaluación postural', 'servicio-evaluacion-postural.jpg'),
    @('SERVICIO', 'Estiramiento guiado', 'servicio-estiramiento-guiado.jpg'),
    @('SERVICIO', 'Masaje de relajación', 'servicio-masaje-relajacion.jpg'),
    @('PRODUCTO', 'Banda elástica de resistencia', 'producto-banda-elastica.jpg'),
    @('PRODUCTO', 'Rodillo de masaje muscular', 'producto-rodillo-masaje.jpg'),
    @('PRODUCTO', 'Pelota de movilidad', 'producto-pelota-movilidad.jpg')
)
$connection = [System.Data.SqlClient.SqlConnection]::new("Server=$Servidor;Database=$Nombre;Integrated Security=True;TrustServerCertificate=True")
$connection.Open()
try {
    foreach ($item in $items) {
        $path = Join-Path (Join-Path $root 'assets/catalogo') $item[2]
        $bytes = [System.IO.File]::ReadAllBytes($path)
        if ($bytes.Length -gt 2097152) { throw "La imagen supera 2 MB: $path" }
        $table = if ($item[0] -eq 'SERVICIO') { 'Servicio' } else { 'Producto' }
        $command = $connection.CreateCommand()
        try {
            $command.CommandText = "INSERT dbo.Imagen (Tipo,EntidadId,Mime,Contenido) SELECT @tipo,x.${table}Id,'image/jpeg',@bytes FROM dbo.$table x WHERE x.NegocioId=1 AND x.Nombre=@nombre AND NOT EXISTS (SELECT 1 FROM dbo.Imagen i WHERE i.Tipo=@tipo AND i.EntidadId=x.${table}Id)"
            [void]$command.Parameters.Add('@tipo',[System.Data.SqlDbType]::VarChar,10)
            [void]$command.Parameters.Add('@nombre',[System.Data.SqlDbType]::NVarChar,120)
            [void]$command.Parameters.Add('@bytes',[System.Data.SqlDbType]::VarBinary,-1)
            $command.Parameters['@tipo'].Value = $item[0]
            $command.Parameters['@nombre'].Value = $item[1]
            $command.Parameters['@bytes'].Value = $bytes
            [void]$command.ExecuteNonQuery()
        }
        finally { $command.Dispose() }
    }
}
finally { $connection.Dispose() }
