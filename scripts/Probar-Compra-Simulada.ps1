[CmdletBinding()]
param([string]$Servidor = 'localhost')

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$db = 'ConectaServicios_Prueba_' + [Guid]::NewGuid().ToString('N')
$sqlcmd = (Get-Command sqlcmd -ErrorAction Stop).Source
$sqlOptions = @('-S', $Servidor, '-E', '-C', '-I', '-b', '-l', '10', '-h', '-1', '-W')
$service = $null
$client = $null
$prepared = $false

function Sql([string]$query) {
    $result = & $sqlcmd @sqlOptions -d $db -Q "SET NOCOUNT ON; $query"
    if ($LASTEXITCODE -ne 0) { throw "Falló SQL: $query" }
    return ($result -join '').Trim()
}
function Request([string]$method, [string]$route, $body, [int]$expected) {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), $route)
    if ($null -ne $body) {
        $request.Content = [Net.Http.StringContent]::new(($body | ConvertTo-Json -Depth 8 -Compress), [Text.Encoding]::UTF8, 'application/json')
    }
    try {
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            $content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ([int]$response.StatusCode -ne $expected) { throw "$method $route -> $([int]$response.StatusCode), esperado $expected. $content" }
            if ($content) { return $content | ConvertFrom-Json }
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}
function Check($condition, [string]$message) {
    if (!$condition) { throw $message }
    Write-Host "OK - $message"
}

try {
    $prepared = $true
    & (Join-Path $PSScriptRoot 'Preparar-Demo.ps1') -Servidor $Servidor -Nombre $db
    Check ((Sql "SELECT COUNT(*) FROM sys.tables WHERE name='NotificacionCompra'") -eq '1') 'Migración 016 aplicada.'
    $productId = Sql @'
DECLARE @negocio int=(SELECT TOP 1 NegocioId FROM dbo.Negocio ORDER BY NegocioId);
DECLARE @categoria int=(SELECT TOP 1 CategoriaId FROM dbo.Categoria WHERE Ambito IN ('PRODUCTO','AMBOS'));
IF @categoria IS NULL BEGIN INSERT dbo.Categoria(Nombre,Ambito) VALUES (N'Producto prueba pago','PRODUCTO'); SET @categoria=SCOPE_IDENTITY(); END;
INSERT dbo.Producto(NegocioId,CategoriaId,Nombre,Precio,ControlaStock,StockDisponible,Activo)
VALUES (@negocio,@categoria,N'Producto prueba pago',12.50,1,1,1);
SELECT CONVERT(int,SCOPE_IDENTITY());
'@
    $businessId = Sql "SELECT NegocioId FROM dbo.Producto WHERE ProductoId=$productId"
    $sellerId = Sql "SELECT PrestadorId FROM dbo.Negocio WHERE NegocioId=$businessId"
    $project = Join-Path $repo 'src/ConectaServicios.Api'
    & dotnet build (Join-Path $project 'ConectaServicios.Api.csproj') --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de API.' }
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start(); $url = "http://127.0.0.1:$($listener.LocalEndpoint.Port)"; $listener.Stop()
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = (Get-Command dotnet).Source
    $start.WorkingDirectory = $project
    $start.Arguments = '"bin\Debug\net10.0\ConectaServicios.Api.dll"'
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.EnvironmentVariables['ASPNETCORE_URLS'] = $url
    $start.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $start.EnvironmentVariables['ConnectionStrings__ConectaServicios'] = "Server=$Servidor;Database=$db;Integrated Security=True;TrustServerCertificate=True"
    $service = [Diagnostics.Process]::Start($start)
    $stdout = $service.StandardOutput.ReadToEndAsync()
    $stderr = $service.StandardError.ReadToEndAsync()
    $client = [Net.Http.HttpClient]::new()
    $client.BaseAddress = [Uri]$url
    for ($attempt=0; $attempt -lt 40; $attempt++) {
        if ($service.HasExited) { throw "La API terminó: $($stderr.Result)" }
        try { $null=Request GET '/api/productos' $null 200; break }
        catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 250 }
    }
    $session = Request POST '/api/auth/registro' @{correo=([Guid]::NewGuid().ToString('N')+'@example.invalid');contrasena='PruebaLocal123!';nombres='Cliente';apellidoPaterno='Prueba';aceptaTerminos=$true;aceptaPrivacidad=$true} 200
    $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$session.accessToken)
    $buyerId = (Request GET '/api/cuenta' $null 200).cuentaId
    $orderBody = @{negocioId=[int]$businessId;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=[int]$productId;cantidad=1})}
    $first = Request POST '/api/reservas-productos' $orderBody 201
    $secondBody = @{negocioId=[int]$businessId;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=[int]$productId;cantidad=1})}
    $second = Request POST '/api/reservas-productos' $secondBody 201
    Check ((Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId") -eq '1') 'Dos pedidos pendientes conservan la última unidad.'
    $pay1 = Request POST '/api/pagos' @{reservaProductoId=$first.reservaProductoId;metodoPago='TARJETA';claveOperacion=[Guid]::NewGuid().ToString()} 201
    $pay2 = Request POST '/api/pagos' @{reservaProductoId=$second.reservaProductoId;metodoPago='TARJETA';claveOperacion=[Guid]::NewGuid().ToString()} 201
    $event1 = @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta='4000000000000001'}
    $approved = Request POST "/api/pagos/$($pay1.pagoId)/simular" $event1 200
    $null = Request POST "/api/pagos/$($pay1.pagoId)/simular" $event1 200
    $null = Request POST "/api/pagos/$($pay2.pagoId)/simular" @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta='4000000000000001'} 409
    $stock = Sql "SELECT CONCAT(StockDisponible,',',(SELECT SUM(CONVERT(int,StockDescontado)) FROM dbo.DetalleReservaProducto WHERE ProductoId=$productId)) FROM dbo.Producto WHERE ProductoId=$productId"
    Check ($approved.estado -eq 'APROBADO' -and $stock -eq '0,1') 'Solo un pago descuenta stock; el segundo recibe 409.'
    $notifications = @(Request GET '/api/notificaciones' $null 200)
    $sqlNotices = Sql "SELECT CONCAT(COUNT(*),',',COUNT(DISTINCT CuentaId)) FROM dbo.NotificacionCompra WHERE PagoId=$($pay1.pagoId)"
    Check ($notifications.Count -eq 1 -and $notifications[0].pagoId -eq $pay1.pagoId -and $sqlNotices -eq '2,2') 'Cliente y vendedor tienen un aviso único; el cliente solo ve el suyo.'
    $null = Request PUT "/api/notificaciones/$($notifications[0].notificacionId)/leida" $null 204
    Check ((Sql "SELECT CONVERT(int,Leida) FROM dbo.NotificacionCompra WHERE NotificacionId=$($notifications[0].notificacionId)") -eq '1') 'El cliente puede marcar su aviso como leído.'
    $rejected = Request POST "/api/pagos/$($pay2.pagoId)/simular" @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta='4000000000000002'} 200
    Check ($rejected.estado -eq 'RECHAZADO' -and (Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId") -eq '0') 'El pago rechazado no cambia inventario.'
    $cancel = Request PUT "/api/reservas-productos/$($first.reservaProductoId)/estado" @{estado='CANCELADA';version=$first.version;motivo='Prueba de devolución'} 200
    $null = Request PUT "/api/reservas-productos/$($first.reservaProductoId)/estado" @{estado='CANCELADA';version=$first.version;motivo='Prueba de devolución'} 200
    Check ($cancel.estado -eq 'CANCELADA' -and (Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId") -eq '1') 'Cancelar el pedido pagado repone una sola unidad.'
    Check ((Sql "SELECT COUNT(*) FROM dbo.NotificacionCompra WHERE PagoId=$($pay1.pagoId) AND CorreoEnviadoUtc IS NULL") -eq '2') 'Sin SMTP, ambos correos permanecen pendientes en SQL.'
    Write-Host 'Prueba SQL/API de compra simulada completada.'
} finally {
    if ($client) { $client.Dispose() }
    if ($service) {
        if (!$service.HasExited) { $service.Kill(); $service.WaitForExit() }
        $null = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        $service.Dispose()
    }
    if ($prepared -and $db -match '^ConectaServicios_Prueba_[0-9a-f]{32}$') {
        $cleanup = "IF DB_ID(N'$db') IS NOT NULL EXEC(N'IF EXISTS (SELECT 1 FROM [$db].sys.extended_properties WHERE class=0 AND name=N''ConectaServicios.Demo'' AND CONVERT(nvarchar(10),value)=N''1'') DROP DATABASE [$db]')"
        & $sqlcmd @sqlOptions -d master -Q $cleanup
        if ($LASTEXITCODE -ne 0) { Write-Warning "La base temporal $db requiere limpieza." }
    }
}
