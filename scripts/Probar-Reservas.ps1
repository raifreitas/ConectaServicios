[CmdletBinding()]
param([string] $Servidor = 'localhost')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src\ConectaServicios.Api'
$sqlcmd = (Get-Command sqlcmd).Source
$dotnet = (Get-Command dotnet).Source
$db = 'ConectaServicios_Prueba_' + [Guid]::NewGuid().ToString('N')
$options = @('-S', $Servidor, '-E', '-C', '-b', '-l', '10')
$service = $null
$preparingDatabase = $false
$clients = @()

function Send-Json($client, [string] $route, $data) {
    $json = $data | ConvertTo-Json -Compress
    $content = [Net.Http.StringContent]::new($json, [Text.Encoding]::UTF8, 'application/json')
    return $client.PostAsync($route, $content)
}

function Read-Response($response, [int[]] $expected) {
    $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $status = [int] $response.StatusCode
    if ($status -notin $expected) { throw "HTTP $status, esperado $expected. $text" }
    if ($text) { return ($text | ConvertFrom-Json) }
}

try {
    & $dotnet build (Join-Path $project 'ConectaServicios.Api.csproj') --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación de la API.' }
    $preparingDatabase = $true
    & (Join-Path $PSScriptRoot 'Preparar-Demo.ps1') -Servidor $Servidor -Nombre $db

    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $url = "http://127.0.0.1:$($listener.LocalEndpoint.Port)"
    $listener.Stop()
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $dotnet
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
    $stdoutTask = $service.StandardOutput.ReadToEndAsync()
    $stderrTask = $service.StandardError.ReadToEndAsync()

    $clients = @(1..2 | ForEach-Object {
        $client = [Net.Http.HttpClient]::new()
        $client.BaseAddress = [Uri] $url
        $client.Timeout = [TimeSpan]::FromSeconds(20)
        $client
    })
    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($service.HasExited) { throw 'La API terminó durante el arranque.' }
        try {
            $catalog = $clients[0].GetAsync('/api/servicios').GetAwaiter().GetResult()
            $ready = $true
            break
        } catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 500 }
    }
    if (!$ready) { throw 'La API no respondió a tiempo.' }
    $catalogPage = Read-Response $catalog 200
    $services = @($catalogPage.items)
    if (!$services.Count) { throw 'El catálogo de Iquitos está vacío.' }
    $entry = $services[0]
    $query = [Uri]::EscapeDataString($entry.nombre)
    $matchesPage = Read-Response ($clients[0].GetAsync("/api/servicios?buscar=$query").Result) 200
    $matchesByName = @($matchesPage.items)
    if ($entry.servicioId -notin @($matchesByName | ForEach-Object { $_.servicioId })) { throw 'La búsqueda no devuelve el servicio por nombre.' }
    $slots = @(Read-Response ($clients[0].GetAsync("/api/servicios/$($entry.servicioId)/turnos").Result) 200)
    if (!$slots.Count -or [decimal]$entry.precio -le 0) { throw 'Se esperaba un servicio con precio y disponibilidad.' }
    $slot = $slots[0]
    $anonymous = $clients[0].GetAsync('/api/reservas').Result
    if ([int]$anonymous.StatusCode -ne 401) { throw 'Las reservas requieren autenticación.' }
    $credentials = @()
    foreach ($client in $clients) {
        $email = [Guid]::NewGuid().ToString('N') + '@example.invalid'
        $password = [Guid]::NewGuid().ToString('N') + 'aB!7'
        $credentials += @{ correo = $email; contrasena = $password }
        $response = (Send-Json $client '/api/auth/registro' @{ correo=$email; contrasena=$password; nombres='Prueba'; apellidoPaterno='Agenda'; aceptaTerminos=$true; aceptaPrivacidad=$true }).Result
        $token = Read-Response $response @(200,201)
        if (!$token.accessToken) { throw 'El registro no devolvió una sesión.' }
        $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $token.accessToken)
    }

    $request = @{ servicioId=$entry.servicioId; turnoId=$slot.turnoId }
    $first = Send-Json $clients[0] '/api/reservas' $request
    $second = Send-Json $clients[1] '/api/reservas' $request
    $responses = @($first.GetAwaiter().GetResult(), $second.GetAwaiter().GetResult())
    $codes = @($responses | ForEach-Object { [int]$_.StatusCode })
    if (($codes | Sort-Object) -join ',' -ne '201,409') {
        $details = $responses | ForEach-Object { $_.Content.ReadAsStringAsync().Result }
        throw "Doble reserva: HTTP $codes. $details"
    }
    $winner = [Array]::IndexOf($codes, 201)
    $reservation = Read-Response $responses[$winner] 201
    $login = Read-Response ((Send-Json $clients[$winner] '/api/auth/login' $credentials[$winner]).Result) 200
    $clients[$winner].DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $login.accessToken)
    $route = "/api/reservas/$($reservation.reservaId)"
    $receipt = Read-Response ($clients[$winner].GetAsync($route).Result) 200
    $mine = @(Read-Response ($clients[$winner].GetAsync('/api/reservas').Result) 200)
    if ($mine.Count -ne 1 -or $receipt.estado -ne 'PENDIENTE' -or $receipt.precioAcordado -ne $entry.precio) {
        throw 'El estado, el precio o la lista de reservas del titular no coinciden.'
    }
    $others = @(Read-Response ($clients[1-$winner].GetAsync('/api/reservas').Result) 200)
    $private = $clients[1-$winner].GetAsync($route).Result
    if ($others.Count -ne 0 -or [int]$private.StatusCode -ne 404) { throw 'Una cuenta pudo consultar una reserva ajena.' }
    $remaining = @(Read-Response ($clients[0].GetAsync("/api/servicios/$($entry.servicioId)/turnos").Result) 200)
    if ($slot.turnoId -in @($remaining | ForEach-Object { $_.turnoId })) { throw 'El turno ocupado sigue disponible.' }
    Write-Host 'Verificado: registro, login, catálogo, turnos, una reserva creada (201), un conflicto (409) y consulta privada del estado.'
} finally {
    foreach ($client in $clients) { $client.Dispose() }
    if ($service) {
        if (!$service.HasExited) { $service.Kill(); $service.WaitForExit() }
        $apiOutput = $stdoutTask.GetAwaiter().GetResult() + $stderrTask.GetAwaiter().GetResult()
        if ($apiOutput) { Write-Host "Salida de la API:`n$apiOutput" }
        $service.Dispose()
    }
    # Solo se elimina la base efímera con GUID y marca creados por esta ejecución.
    if ($preparingDatabase -and $db -match '^ConectaServicios_Prueba_[0-9a-f]{32}$') {
        $cleanup = "IF DB_ID(N'$db') IS NOT NULL EXEC(N'IF EXISTS (SELECT 1 FROM [$db].sys.extended_properties WHERE class=0 AND name=N''ConectaServicios.Demo'' AND CONVERT(nvarchar(10),value)=N''1'') DROP DATABASE [$db]')"
        & $sqlcmd @options -d master -Q $cleanup
        if ($LASTEXITCODE -ne 0) { Write-Warning "La base temporal $db requiere limpieza." }
    }
}
