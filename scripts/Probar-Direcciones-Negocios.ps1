[CmdletBinding()]
param([string] $Servidor = 'localhost')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src\ConectaServicios.Api'
$sqlcmd = (Get-Command sqlcmd).Source
$dotnet = (Get-Command dotnet).Source
$db = 'ConectaServicios_Prueba_' + [Guid]::NewGuid().ToString('N')
$options = @('-S', $Servidor, '-E', '-C', '-I', '-b', '-l', '10')
$service = $null
$clients = @()
$preparingDatabase = $false
$script:passed = 0

function Check($condition, [string] $message) {
	if (!$condition) { throw $message }
	$script:passed++
	Write-Host "OK - $message"
}

function Send($client, [string] $method, [string] $route, $data = $null) {
	$request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), $route)
	if ($null -ne $data) {
		$request.Content = [Net.Http.StringContent]::new(($data | ConvertTo-Json -Depth 8 -Compress), [Text.Encoding]::UTF8, 'application/json')
	}
	try { return $client.SendAsync($request).GetAwaiter().GetResult() }
	finally { $request.Dispose() }
}

function Read($response, [int] $expected) {
	try {
		$body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
		if ([int]$response.StatusCode -ne $expected) { throw "HTTP $([int]$response.StatusCode), esperado $expected. $body" }
		if ($body) { return ($body | ConvertFrom-Json) }
	} finally { $response.Dispose() }
}

function Sql([string] $query) {
	$result = & $sqlcmd @options -d $db -h -1 -W -Q "SET NOCOUNT ON; $query"
	if ($LASTEXITCODE -ne 0) { throw "Falló la preparación/verificación SQL de la prueba. $result" }
	return ($result -join '').Trim()
}

try {
	& $dotnet build (Join-Path $project 'ConectaServicios.Api.csproj') --nologo -v quiet
	if ($LASTEXITCODE -ne 0) { throw 'Falló la compilación.' }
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
	$stdout = $service.StandardOutput.ReadToEndAsync()
	$stderr = $service.StandardError.ReadToEndAsync()
	$clients = @(1..2 | ForEach-Object {
		$client = [Net.Http.HttpClient]::new()
		$client.BaseAddress = [Uri]$url
		$client.Timeout = [TimeSpan]::FromSeconds(20)
		$client
	})
	$ready = $false
	for ($attempt = 0; $attempt -lt 60; $attempt++) {
		if ($service.HasExited) { throw "La API terminó durante el arranque. $($stderr.Result)" }
		try {
			$null = Read (Send $clients[0] GET '/api/ubigeos/departamentos') 200
			$ready = $true
			break
		} catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 500 }
	}
	if (!$ready) { throw 'La API no respondió a tiempo.' }

	$departamentos = @(Read (Send $clients[0] GET '/api/ubigeos/departamentos') 200)
	$provincias = @(Read (Send $clients[0] GET '/api/ubigeos/departamentos/16/provincias') 200)
	$distritos = @(Read (Send $clients[0] GET '/api/ubigeos/provincias/1601/distritos') 200)
	Check ($departamentos.Count -gt 0 -and $provincias.Count -gt 0 -and $distritos.distritoId -contains '160101') 'Consulta pública y jerárquica de ubigeos.'
	$departamentoInvalido = Read (Send $clients[0] GET '/api/ubigeos/departamentos/abc/provincias') 400
	$provinciaInvalida = Read (Send $clients[0] GET '/api/ubigeos/provincias/15ab/distritos') 400
	$provinciasSinPadre = @(Read (Send $clients[0] GET '/api/ubigeos/departamentos/00/provincias') 200)
	$distritosSinPadre = @(Read (Send $clients[0] GET '/api/ubigeos/provincias/0000/distritos') 200)
	Check ($departamentoInvalido.detail -ceq 'El código de departamento debe tener dos dígitos.' -and
		$provinciaInvalida.detail -ceq 'El código de provincia debe tener cuatro dígitos.' -and
		$provinciasSinPadre.Count -eq 0 -and $distritosSinPadre.Count -eq 0) 'Ubigeos mantiene 400 con el mensaje original para códigos inválidos y 200 con listas vacías para códigos sin coincidencias.'
	foreach ($route in @('/api/cuenta/direcciones','/api/negocios')) { $null = Read (Send $clients[0] GET $route) 401 }
	Check $true 'Direcciones y negocios exigen sesión.'

	$accounts = @()
	$solicitantes = @()
	foreach ($client in $clients) {
		$email = [Guid]::NewGuid().ToString('N') + '@example.invalid'
		$session = Read (Send $client POST '/api/auth/registro' @{ correo=$email; contrasena='PruebaLocal123!'; nombres='Prueba'; apellidoPaterno='SprintDos'; aceptaTerminos=$true; aceptaPrivacidad=$true }) 200
		$client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$session.accessToken)
		$document = [string](Get-Random -Minimum 10000000 -Maximum 100000000)
		$null = Read (Send $client POST '/api/cuenta/prestador' @{ tipoPrestador='INDEPENDIENTE'; tipoDocumento='DNI'; numeroDocumento=$document; aceptaCondicionesVendedor=$true; aceptaPublicacion=$true; aceptaPedidos=$true }) 201
		$accounts += $email
		$solicitantes += (Read (Send $client GET '/api/cuenta') 200).cuentaId
	}
	$admin = [Net.Http.HttpClient]::new()
	$admin.BaseAddress = [Uri]$url
	$admin.Timeout = [TimeSpan]::FromSeconds(20)
	$adminSession = Read (Send $admin POST '/api/auth/registro' @{
		correo=([Guid]::NewGuid().ToString('N')+'@example.invalid'); contrasena='PruebaLocal123!'; nombres='Admin'; apellidoPaterno='Prueba'; aceptaTerminos=$true; aceptaPrivacidad=$true
	}) 200
	$admin.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$adminSession.accessToken)
	$adminId = (Read (Send $admin GET '/api/cuenta') 200).cuentaId
	& (Join-Path $PSScriptRoot 'Iniciar-Administrador.ps1') -Servidor $Servidor -Nombre $db -CuentaId $adminId
	foreach ($id in $solicitantes) { $null = Read (Send $admin POST "/api/administracion/solicitudes-prestador/$id/aprobar") 200 }
	$admin.Dispose()
	$parallelClient = [Net.Http.HttpClient]::new()
	$parallelClient.BaseAddress = [Uri]$url
	$parallelClient.Timeout = [TimeSpan]::FromSeconds(20)
	$parallelClient.DefaultRequestHeaders.Authorization = $clients[0].DefaultRequestHeaders.Authorization
	$clients += $parallelClient

	$address = Read (Send $clients[0] POST '/api/cuenta/direcciones' @{
		distritoId='160101'; linea='Dirección privada de prueba'; referencia='Referencia'; latitud=$null; longitud=$null
	}) 201
	$null = Read (Send $clients[0] PUT "/api/cuenta/direcciones/$($address.direccionId)/predeterminada") 204
	$mine = @(Read (Send $clients[0] GET '/api/cuenta/direcciones') 200)
	Check ($mine.Count -eq 1 -and $mine[0].predeterminada) 'Alta, consulta y selección de dirección predeterminada propia.'
	$editedAddress = Read (Send $clients[0] PUT "/api/cuenta/direcciones/$($address.direccionId)" @{
		distritoId='160101'; linea='Dirección propia editada'; referencia='Referencia'; latitud=$null; longitud=$null
	}) 200
	Check ($editedAddress.linea -eq 'Dirección propia editada' -and $editedAddress.predeterminada) 'Edición propia conserva la dirección predeterminada.'
	$null = Sql "IF (SELECT CuentaId FROM dbo.Direccion WHERE DireccionId=$($address.direccionId)) <> (SELECT CuentaId FROM dbo.Cuenta WHERE Correo=N'$($accounts[0])') THROW 51000, 'Propietario de dirección incorrecto', 1"
	$null = Read (Send $clients[1] PUT "/api/cuenta/direcciones/$($address.direccionId)" @{
		distritoId='160101'; linea='Intento ajeno'; referencia=$null; latitud=$null; longitud=$null
	}) 404
	$null = Read (Send $clients[1] PUT "/api/cuenta/direcciones/$($address.direccionId)/predeterminada") 404
	$null = Read (Send $clients[1] DELETE "/api/cuenta/direcciones/$($address.direccionId)") 404
	$null = Read (Send $clients[0] DELETE "/api/cuenta/direcciones/$($address.direccionId)") 204
	$mine = @(Read (Send $clients[0] GET '/api/cuenta/direcciones') 200)
	Check ($mine.Count -eq 0) 'La cuenta ajena no puede editar, seleccionar o eliminar la dirección; el titular puede eliminarla y limpiar su predeterminada.'

	$inactiveBusiness = Read (Send $clients[0] POST '/api/negocios' @{
		nombreComercial='Negocio con sede inactiva'; descripcion='No debe crearse'; primeraSede=@{
			nombre='Sede inactiva'; telefono=$null; distritoId='160101'; linea='Av. Prueba 50'; referencia=$null
			latitud=$null; longitud=$null; ofreceDelivery=$false; activa=$false
		}
	}) 400
	Check $true 'Se rechaza crear un negocio activo con primera sede inactiva.'
	$business = Read (Send $clients[0] POST '/api/negocios' @{
		nombreComercial='Negocio sprint dos'; descripcion='Prueba de sedes'; primeraSede=@{
			nombre='Sede principal'; telefono=$null; distritoId='160101'; linea='Av. Prueba 100'; referencia=$null
			latitud=$null; longitud=$null; ofreceDelivery=$false
		}
	}) 201
	$businessId = $business.negocioId
	$sites = @(Read (Send $clients[0] GET "/api/negocios/$businessId/sedes") 200)
	Check ($sites.Count -eq 1 -and $sites[0].activa -and $sites[0].esPrincipal -and $business.sedesActivas -eq 1) 'Alta atómica del negocio con primera sede activa y principal.'
	$null = Sql "IF (SELECT d.CuentaId FROM dbo.Sede s JOIN dbo.Direccion d ON d.DireccionId=s.DireccionId WHERE s.SedeId=$($sites[0].sedeId)) IS NOT NULL THROW 51000, 'La dirección de sede no debe ser de cuenta', 1"
	$null = Read (Send $clients[1] GET "/api/negocios/$businessId") 404

	$second = Read (Send $clients[0] POST "/api/negocios/$businessId/sedes" @{
		nombre='Sede secundaria'; telefono=$null; distritoId='160101'; linea='Calle Prueba 200'; referencia=$null
		latitud=$null; longitud=$null; ofreceDelivery=$true; esPrincipal=$false; activa=$true
	}) 201
	$promocion = Read (Send $clients[0] PUT "/api/negocios/$businessId/sedes/$($second.sedeId)" @{
		nombre=$second.nombre; telefono=$second.telefono; distritoId=$second.distritoId; linea=$second.linea
		referencia=$second.referencia; latitud=$second.latitud; longitud=$second.longitud
		ofreceDelivery=$second.ofreceDelivery; esPrincipal=$true; activa=$true
	}) 200
	$principales = @(Read (Send $clients[0] GET "/api/negocios/$businessId/sedes") 200 | Where-Object esPrincipal)
	Check ($promocion.esPrincipal -and $principales.Count -eq 1 -and $principales[0].sedeId -eq $second.sedeId) 'Cambiar la sede principal deja únicamente la nueva principal.'
	$firstUpdate = @{
		nombre=$sites[0].nombre; telefono=$sites[0].telefono; distritoId=$sites[0].distritoId; linea=$sites[0].linea
		referencia=$sites[0].referencia; latitud=$sites[0].latitud; longitud=$sites[0].longitud
		ofreceDelivery=$sites[0].ofreceDelivery; esPrincipal=$false; activa=$false
	}
	$secondUpdate = @{
		nombre=$second.nombre; telefono=$second.telefono; distritoId=$second.distritoId; linea=$second.linea
		referencia=$second.referencia; latitud=$second.latitud; longitud=$second.longitud
		ofreceDelivery=$second.ofreceDelivery; esPrincipal=$false; activa=$false
	}
	$requests = @(
		[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Put, "/api/negocios/$businessId/sedes/$($sites[0].sedeId)"),
		[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Put, "/api/negocios/$businessId/sedes/$($second.sedeId)")
	)
	$requests[0].Content = [Net.Http.StringContent]::new(($firstUpdate | ConvertTo-Json -Compress), [Text.Encoding]::UTF8, 'application/json')
	$requests[1].Content = [Net.Http.StringContent]::new(($secondUpdate | ConvertTo-Json -Compress), [Text.Encoding]::UTF8, 'application/json')
	try {
		$tasks = @($clients[0].SendAsync($requests[0]), $parallelClient.SendAsync($requests[1]))
		$responses = @($tasks[0].GetAwaiter().GetResult(), $tasks[1].GetAwaiter().GetResult())
		$codes = @($responses | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
		foreach ($response in $responses) { $response.Dispose() }
	} finally { foreach ($request in $requests) { $request.Dispose() } }
	Check (($codes -join ',') -eq '200,409') 'Dos desactivaciones simultáneas conservan al menos una sede activa.'
	$sites = @(Read (Send $clients[0] GET "/api/negocios/$businessId/sedes") 200)
	$remaining = @($sites | Where-Object { $_.activa })[0]
	$remainingUpdate = @{
		nombre=$remaining.nombre; telefono=$remaining.telefono; distritoId=$remaining.distritoId; linea=$remaining.linea
		referencia=$remaining.referencia; latitud=$remaining.latitud; longitud=$remaining.longitud
		ofreceDelivery=$remaining.ofreceDelivery; esPrincipal=$false; activa=$false
	}
	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId/sedes/$($remaining.sedeId)" $remainingUpdate) 409
	Check $true 'Se bloquea la desactivación de la última sede activa de un negocio activo.'

	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId" @{
		nombreComercial=$business.nombreComercial; descripcion=$business.descripcion; estado='SUSPENDIDO'
	}) 200
	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId/sedes/$($remaining.sedeId)" $remainingUpdate) 200
	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId" @{
		nombreComercial=$business.nombreComercial; descripcion=$business.descripcion; estado='ACTIVO'
	}) 409
	$remainingUpdate.esPrincipal = $true
	$remainingUpdate.activa = $true
	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId/sedes/$($remaining.sedeId)" $remainingUpdate) 200
	$active = Read (Send $clients[0] PUT "/api/negocios/$businessId" @{
		nombreComercial=$business.nombreComercial; descripcion=$business.descripcion; estado='ACTIVO'
	}) 200
	Check ($active.estado -eq 'ACTIVO' -and $active.sedesActivas -eq 1) 'La reactivación exige y conserva al menos una sede activa.'

	$openapi = Read (Send $clients[0] GET '/openapi/v1.json') 200
	Check ($null -ne $openapi.paths.'/api/negocios'.post.security -and $null -ne $openapi.paths.'/api/cuenta/direcciones'.get.security) 'OpenAPI marca como protegidas las rutas de negocios y direcciones.'
	Write-Host "Sprint 2 verificado: $script:passed grupos de comprobaciones satisfactorios."
} finally {
	foreach ($client in $clients) { $client.Dispose() }
	if ($service) {
		if (!$service.HasExited) { $service.Kill(); $service.WaitForExit() }
		$service.Dispose()
	}
	if ($preparingDatabase -and $db -match '^ConectaServicios_Prueba_[0-9a-f]{32}$') {
		$cleanup = "IF DB_ID(N'$db') IS NOT NULL EXEC(N'IF EXISTS (SELECT 1 FROM [$db].sys.extended_properties WHERE class=0 AND name=N''ConectaServicios.Demo'' AND CONVERT(nvarchar(10),value)=N''1'') DROP DATABASE [$db]')"
		& $sqlcmd @options -d master -Q $cleanup
		if ($LASTEXITCODE -ne 0) { Write-Warning "La base temporal $db requiere limpieza." }
	}
}
