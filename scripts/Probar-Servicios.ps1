[CmdletBinding()]
param([string] $Servidor = 'localhost')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src\ConectaServicios.Api'
$sqlcmd = (Get-Command sqlcmd -ErrorAction Stop).Source
$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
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

function New-Request([string] $method, [string] $route, $data = $null) {
	$request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), $route)
	if ($null -ne $data) {
		$request.Content = [Net.Http.StringContent]::new(($data | ConvertTo-Json -Depth 8 -Compress), [Text.Encoding]::UTF8, 'application/json')
	}
	return $request
}

function Send($client, [string] $method, [string] $route, $data = $null) {
	$request = New-Request $method $route $data
	try { return $client.SendAsync($request).GetAwaiter().GetResult() }
	finally { $request.Dispose() }
}

function Read($response, [int[]] $expected) {
	try {
		$body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
		if ([int]$response.StatusCode -notin $expected) { throw "HTTP $([int]$response.StatusCode), esperado $expected. $body" }
		if ($body) { return ($body | ConvertFrom-Json) }
	} finally { $response.Dispose() }
}

function Sql([string] $query) {
	$result = & $sqlcmd @options -d $db -h -1 -W -Q "SET NOCOUNT ON; $query"
	if ($LASTEXITCODE -ne 0) { throw "Falló SQL de la prueba. $result" }
	return ($result -join '').Trim()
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
	$stdout = $service.StandardOutput.ReadToEndAsync()
	$stderr = $service.StandardError.ReadToEndAsync()
	$clients = @(1..3 | ForEach-Object {
		$client = [Net.Http.HttpClient]::new()
		$client.BaseAddress = [Uri]$url
		$client.Timeout = [TimeSpan]::FromSeconds(20)
		$client
	})
	$ready = $false
	for ($attempt = 0; $attempt -lt 60; $attempt++) {
		if ($service.HasExited) { throw "La API terminó durante el arranque. $($stderr.Result)" }
		try {
			$null = Read (Send $clients[0] GET '/api/servicios') 200
			$ready = $true
			break
		} catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 500 }
	}
	if (!$ready) { throw 'La API no respondió a tiempo.' }

	$null = Read (Send $clients[0] GET '/api/administracion/categorias') 401
	$null = Read (Send $clients[0] POST '/api/administracion/categorias' @{ nombre='Sin permiso'; ambito='SERVICIO' }) 401
	Check $true 'Administración de categorías exige autenticación.'

	$profiles = @()
	foreach ($client in $clients) {
		$email = [Guid]::NewGuid().ToString('N') + '@example.invalid'
		$session = Read (Send $client POST '/api/auth/registro' @{ correo=$email; contrasena='PruebaLocal123!'; nombres='Prueba'; apellidoPaterno='Servicios'; aceptaTerminos=$true; aceptaPrivacidad=$true }) 200
		$client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $session.accessToken)
		$profiles += Read (Send $client GET '/api/cuenta') 200
	}
	$null = Read (Send $clients[0] POST '/api/cuenta/prestador' @{ tipoPrestador='INDEPENDIENTE'; tipoDocumento='DNI'; numeroDocumento=[string](Get-Random -Minimum 10000000 -Maximum 100000000); aceptaCondicionesVendedor=$true; aceptaPublicacion=$true; aceptaPedidos=$true }) 201
	$null = Read (Send $clients[0] GET '/api/administracion/categorias') 403
	Check $true 'Una cuenta autenticada sin rol administrador no puede administrar categorías.'

	& (Join-Path $PSScriptRoot 'Iniciar-Administrador.ps1') -Servidor $Servidor -Nombre $db -CuentaId $profiles[1].cuentaId
	$adminSession = Read (Send $clients[1] POST '/api/auth/login' @{ correo=($profiles[1].correo); contrasena='PruebaLocal123!' }) 200
	$clients[1].DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $adminSession.accessToken)
	$null = Read (Send $clients[1] POST "/api/administracion/solicitudes-prestador/$($profiles[0].cuentaId)/aprobar") 200
	$adminCategories = @(Read (Send $clients[1] GET '/api/administracion/categorias') 200)
	$publicCategories = @(Read (Send $clients[2] GET '/api/categorias') 200)
	Check ($publicCategories.Count -gt 0 -and $adminCategories.Count -eq $publicCategories.Count) 'Listado público y administrativo de categorías.'

	$altaCategoria = Send $clients[1] POST '/api/administracion/categorias' @{ nombre=('Categoría sprint3 ' + [Guid]::NewGuid().ToString('N')); ambito='SERVICIO' }
	$ubicacionCategoria = $altaCategoria.Headers.Location
	$category = Read $altaCategoria 201
	$null = Read (Send $clients[1] POST '/api/administracion/categorias' @{ nombre=''; ambito='INVALIDO' }) 400
	$null = Read (Send $clients[1] POST '/api/administracion/categorias' @{ nombre=$category.nombre; ambito='SERVICIO' }) 409
	Check ($category.ambito -eq 'SERVICIO' -and $ubicacionCategoria.OriginalString -eq "/api/administracion/categorias/$($category.categoriaId)") 'Alta, ámbito, validación, unicidad y encabezado Location de categorías.'

	$business = Read (Send $clients[0] POST '/api/negocios' @{
		nombreComercial=('Negocio servicios ' + [Guid]::NewGuid().ToString('N').Substring(0,8)); descripcion='Prueba Sprint 3'; primeraSede=@{
			nombre='Sede principal'; telefono=$null; distritoId='160101'; linea='Av. Prueba 350'; referencia=$null
			latitud=$null; longitud=$null; ofreceDelivery=$false
		}
	}) 201
	$businessId = $business.negocioId
	$null = Read (Send $clients[1] GET "/api/negocios/$businessId/servicios") 403
	$null = Read (Send $clients[2] GET "/api/negocios/$businessId/servicios") 403
	$null = Read (Send $clients[0] GET '/api/negocios/2147483647/servicios') 404
	Check $true 'La administración de servicios requiere rol prestador y oculta negocios ajenos/inexistentes.'

	$productCategory = Read (Send $clients[1] POST '/api/administracion/categorias' @{ nombre=('Solo productos ' + [Guid]::NewGuid().ToString('N')); ambito='PRODUCTO' }) 201
	$invalidService = @{ categoriaId=$productCategory.categoriaId; nombre='Servicio incompatible'; descripcion=$null; duracionMinutos=30; precio=20; admiteDomicilio=$false; activo=$true }
	$null = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $invalidService) 400
	$invalidService.categoriaId = 2147483647
	$invalidService.nombre = 'Categoría inexistente'
	$null = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $invalidService) 400
	Check $true 'Se rechazan categorías PRODUCTO o inexistentes al crear servicios.'

	$serviceData = @{ categoriaId=$category.categoriaId; nombre=('Servicio sprint3 ' + [Guid]::NewGuid().ToString('N').Substring(0,8)); descripcion='Servicio de prueba'; duracionMinutos=30; precio=45.50; admiteDomicilio=$true; activo=$true }
	$created = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $serviceData) 201
	$serviceId = $created.servicioId
	$ownerServices = @(Read (Send $clients[0] GET "/api/negocios/$businessId/servicios") 200)
	$null = Read (Send $clients[2] GET "/api/negocios/$businessId/servicios") 403
	Check ($created.activo -and $created.precio -eq 45.50 -and $ownerServices.Count -eq 1) 'El propietario crea y lista servicios propios.'

	$invalidPrice = $serviceData.Clone()
	$invalidPrice.nombre = 'Precio inválido'
	$invalidPrice.precio = 0
	$null = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $invalidPrice) 400
	$invalidDuration = $serviceData.Clone()
	$invalidDuration.duracionMinutos = 721
	$null = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $invalidDuration) 400
	$null = Read (Send $clients[2] PUT "/api/negocios/$businessId/servicios/$serviceId" $serviceData) 403
	$serviceData.descripcion = 'Descripción modificada'
	$serviceData.activo = $false
	$updated = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $serviceData) 200
	Check (!$updated.activo -and $updated.descripcion -eq 'Descripción modificada') 'Validación, edición y desactivación del servicio sin reservas comprometidas.'

	$detail = Read (Send $clients[2] GET "/api/servicios/$($created.servicioId)") 404
	$serviceData.activo = $true
	$serviceData.descripcion = 'Servicio de prueba'
	$republished = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $serviceData) 200
	$detail = Read (Send $clients[2] GET "/api/servicios/$serviceId") 200
	$page = Read (Send $clients[2] GET "/api/servicios?buscar=$([Uri]::EscapeDataString($serviceData.nombre))&negocioId=$businessId&categoriaId=$($category.categoriaId)&precioMin=45.50&precioMax=45.50&pagina=1&tamanoPagina=1") 200
	Check ($detail.servicioId -eq $serviceId -and $page.total -eq 1 -and $page.items.Count -eq 1 -and $page.items[0].servicioId -eq $serviceId) 'Detalle público, filtros combinados y paginación del catálogo.'
	$emptyPage = Read (Send $clients[2] GET "/api/servicios?negocioId=$businessId&pagina=2&tamanoPagina=1") 200
	Check ($emptyPage.total -eq 1 -and $emptyPage.items.Count -eq 0) 'Paginación devuelve total y página vacía de forma coherente.'
	$null = Read (Send $clients[2] GET '/api/servicios?pagina=0') 400
	$null = Read (Send $clients[2] GET '/api/servicios?precioMin=20&precioMax=10') 400
	Check $true 'Se rechazan página y rango de precios inválidos.'

	$null = Read (Send $clients[1] PUT "/api/administracion/categorias/$($category.categoriaId)" @{ nombre=$category.nombre; ambito='PRODUCTO' }) 409
	$renamed = Read (Send $clients[1] PUT "/api/administracion/categorias/$($category.categoriaId)" @{ nombre=($category.nombre + ' editada'); ambito='AMBOS' }) 200
	Check ($renamed.ambito -eq 'AMBOS') 'Edición de categoría y protección del ámbito incompatible con servicios existentes.'
	$mensajeCategoriaEnUso = 'No se puede eliminar una categoría utilizada por servicios o productos.'
	$restringidaServicio = Read (Send $clients[1] DELETE "/api/administracion/categorias/$($category.categoriaId)") 409
	$null = Read (Send $clients[1] DELETE "/api/administracion/categorias/$($productCategory.categoriaId)") 204
	$null = Read (Send $clients[1] DELETE "/api/administracion/categorias/$($productCategory.categoriaId)") 404
	Check ($restringidaServicio.detail -ceq $mensajeCategoriaEnUso) 'Eliminación devuelve 409 y conserva el mensaje para una categoría referenciada por un servicio. Una categoría libre devuelve 204 y luego 404.'

	$categoriaUsadaPorProducto = Read (Send $clients[1] POST '/api/administracion/categorias' @{
		nombre='Categoría con producto'; ambito='PRODUCTO'
	}) 201
	$null = Read (Send $clients[0] POST "/api/negocios/$businessId/productos" @{
		categoriaId=$categoriaUsadaPorProducto.categoriaId; nombre='Producto que protege categoría'
		precio=20; controlaStock=$false; activo=$true
	}) 200
	$restringidaProducto = Read (Send $clients[1] DELETE "/api/administracion/categorias/$($categoriaUsadaPorProducto.categoriaId)") 409
	Check ($restringidaProducto.detail -ceq $mensajeCategoriaEnUso) 'Eliminación devuelve 409 con el mismo mensaje para una categoría referenciada por un producto.'

    # Precios, prueba 1. Alta y edición rechazan desbordamientos y aceptan el límite SQL.
    $fueraDeRango = $serviceData.Clone()
    $fueraDeRango.nombre = 'Precio fuera de rango'
    $fueraDeRango.precio = 100000000
    $null = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $fueraDeRango) 400
    $null = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $fueraDeRango) 400
    $conservado = Read (Send $clients[2] GET "/api/servicios/$serviceId") 200
    if ($conservado.precio -ne 45.50) { throw 'Un precio rechazado alteró el servicio.' }
    $limite = $serviceData.Clone()
    $limite.nombre = 'Servicio precio máximo'
    $limite.precio = 99999999.99
    $creadoLimite = Read (Send $clients[0] POST "/api/negocios/$businessId/servicios" $limite) 201
    $editadoLimite = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$($creadoLimite.servicioId)" $limite) 200
    Check ($creadoLimite.precio -eq 99999999.99 -and $editadoLimite.precio -eq 99999999.99) 'Precios 1/2 - Alta y edición devuelven 400 fuera de rango y aceptan exactamente 99999999.99.'

    # Precios, prueba 2. Ambos filtros rechazan valores excesivos y funcionan en el límite.
    $null = Read (Send $clients[2] GET '/api/servicios?precioMin=100000000') 400
    $null = Read (Send $clients[2] GET '/api/servicios?precioMax=100000000') 400
    $paginaLimite = Read (Send $clients[2] GET "/api/servicios?negocioId=$businessId&precioMin=99999999.99&precioMax=99999999.99") 200
    $paginaDesdeCero = Read (Send $clients[2] GET "/api/servicios?negocioId=$businessId&precioMin=0&precioMax=99999999.99") 200
    Check ($paginaLimite.total -eq 1 -and $paginaLimite.items[0].servicioId -eq $creadoLimite.servicioId -and $paginaDesdeCero.total -eq 2) 'Precios 2/2 - Filtros mínimo y máximo devuelven 400 fuera de rango y 200 en los extremos válidos.'

    # Se prepara la agenda por SQL porque su administración corresponde al sprint 4.
    $turnoId = Sql @"
SET DATEFIRST 1;
DECLARE @fecha date=DATEADD(day,2,CONVERT(date,SYSUTCDATETIME()));
DECLARE @sede int=(SELECT TOP(1) SedeId FROM dbo.Sede WHERE NegocioId=$businessId AND Activa=1);
INSERT dbo.Profesional(NegocioId,Nombres,ApellidoPaterno) VALUES ($businessId,N'Profesional',N'Pruebas');
DECLARE @profesional int=SCOPE_IDENTITY();
INSERT dbo.ProfesionalServicio(ProfesionalId,ServicioId) VALUES (@profesional,$serviceId);
INSERT dbo.Horario(ProfesionalId,SedeId,DiaSemana,HoraInicio,HoraFin,VigenciaDesde)
VALUES (@profesional,@sede,DATEPART(weekday,@fecha),'09:00','18:00',@fecha);
DECLARE @horario int=SCOPE_IDENTITY();
DECLARE @inicio datetime2=DATEADD(hour,15,CONVERT(datetime2,@fecha));
INSERT dbo.Turno(HorarioId,FechaHoraInicioUtc,FechaHoraFinUtc) VALUES (@horario,@inicio,DATEADD(minute,30,@inicio));
SELECT CONVERT(int,SCOPE_IDENTITY());
"@
    $reserva = Read (Send $clients[2] POST '/api/reservas' @{servicioId=$serviceId;turnoId=[int]$turnoId}) 201
    # La modalidad a domicilio y los cambios de estado por API corresponden al sprint 5.
    $null = Sql @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
INSERT dbo.Direccion(CuentaId,DistritoId,Linea) VALUES ($($profiles[2].cuentaId),'160101',N'Domicilio de prueba');
DECLARE @direccion int=SCOPE_IDENTITY();
INSERT dbo.ReservaDomicilio(ReservaId,DireccionId) VALUES ($($reserva.reservaId),@direccion);
COMMIT;
"@
    # Domicilio, prueba 1. Un rechazo debe conservar también los otros campos del servicio.
    $sinDomicilio = $serviceData.Clone()
    $sinDomicilio.admiteDomicilio = $false
    $sinDomicilio.precio = 80
    $null = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $sinDomicilio) 409
    $trasRechazo = Read (Send $clients[2] GET "/api/servicios/$serviceId") 200
    $pendiente = Sql "SELECT COUNT(*) FROM dbo.Reserva r JOIN dbo.ReservaDomicilio d ON d.ReservaId=r.ReservaId WHERE r.ReservaId=$($reserva.reservaId) AND r.Estado='PENDIENTE'"
    Check ($trasRechazo.admiteDomicilio -and $trasRechazo.precio -eq 45.50 -and $pendiente -eq '1') 'Domicilio 1/2 - Una reserva pendiente impide retirar domicilio (409) y el servicio conserva sus datos.'

    # Domicilio, prueba 2. Una confirmada también bloquea el cambio. Cancelarla permite editar la oferta.
    $null = Sql "UPDATE dbo.Reserva SET Estado='CONFIRMADA' WHERE ReservaId=$($reserva.reservaId)"
    $null = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $sinDomicilio) 409
    $null = Sql "UPDATE dbo.Reserva SET Estado='CANCELADA' WHERE ReservaId=$($reserva.reservaId)"
    $retirado = Read (Send $clients[0] PUT "/api/negocios/$businessId/servicios/$serviceId" $sinDomicilio) 200
    $historia = Sql "SELECT COUNT(*) FROM dbo.HistorialEstadoReserva WHERE ReservaId=$($reserva.reservaId)"
    $cancelada = Sql "SELECT COUNT(*) FROM dbo.Reserva r JOIN dbo.ReservaDomicilio d ON d.ReservaId=r.ReservaId WHERE r.ReservaId=$($reserva.reservaId) AND r.Estado='CANCELADA' AND r.PrecioAcordado=45.50"
    Check (!$retirado.admiteDomicilio -and $retirado.precio -eq 80 -and $historia -eq '3' -and $cancelada -eq '1') 'Domicilio 2/2 - Confirmada bloquea (409), cancelada permite (200) y se conservan reserva, precio histórico y eventos.'

	foreach ($editarPrimero in @($true, $false)) {
		$orden = if ($editarPrimero) { 'envío de edición primero' } else { 'envío de asignación primero' }
		$carrera = Read (Send $clients[1] POST '/api/administracion/categorias' @{
			nombre="Categoría concurrencia $orden"; ambito='AMBOS'
		}) 201
		$idCarrera = $carrera.categoriaId
		$editar = New-Request PUT "/api/administracion/categorias/$idCarrera" @{
			nombre=$carrera.nombre; ambito='PRODUCTO'
		}
		$asignar = New-Request POST "/api/negocios/$businessId/servicios" @{
			categoriaId=$idCarrera; nombre="Servicio concurrencia $orden"; duracionMinutos=30
			precio=20; admiteDomicilio=$false; activo=$true
		}
		try {
			# Alternar qué petición tiene margen para tomar primero el bloqueo.
			if ($editarPrimero) {
				$tareaEditar = $clients[1].SendAsync($editar)
				Start-Sleep -Milliseconds 12
				$tareaAsignar = $clients[0].SendAsync($asignar)
			} else {
				$tareaAsignar = $clients[0].SendAsync($asignar)
				Start-Sleep -Milliseconds 12
				$tareaEditar = $clients[1].SendAsync($editar)
			}
			$respuestaEditar = $tareaEditar.GetAwaiter().GetResult()
			$respuestaAsignar = $tareaAsignar.GetAwaiter().GetResult()
			$estadoEditar = [int] $respuestaEditar.StatusCode
			$estadoAsignar = [int] $respuestaAsignar.StatusCode
			$null = Read $respuestaEditar @(200,409)
			$null = Read $respuestaAsignar @(201,400,409)
			$ambitoGuardado = Sql "SELECT Ambito FROM dbo.Categoria WHERE CategoriaId=$idCarrera"
			$referenciasGuardadas = Sql "SELECT COUNT(*) FROM dbo.Servicio WHERE CategoriaId=$idCarrera"
			$edicionValida = $estadoEditar -eq 200 -and $estadoAsignar -in @(400,409) -and $ambitoGuardado -eq 'PRODUCTO' -and $referenciasGuardadas -eq '0'
			$asignacionValida = $estadoAsignar -eq 201 -and $estadoEditar -eq 409 -and $ambitoGuardado -eq 'AMBOS' -and $referenciasGuardadas -eq '1'
			Check ($edicionValida -or $asignacionValida) "Concurrencia ($orden): edición $estadoEditar, asignación $estadoAsignar, ámbito $ambitoGuardado y $referenciasGuardadas referencias de servicio."
		} finally {
			$editar.Dispose()
			$asignar.Dispose()
		}
	}

	$openapi = Read (Send $clients[1] GET '/openapi/v1.json') 200
	Check ($null -ne $openapi.paths.'/api/servicios'.get -and $null -ne $openapi.paths.'/api/servicios/{id}'.get -and $null -ne $openapi.paths.'/api/administracion/categorias'.post.security -and $null -ne $openapi.paths.'/api/negocios/{negocioId}/servicios'.post.security) 'OpenAPI documenta catálogo público y rutas de administración protegidas.'
	Write-Host "Sprint 3 verificado: $script:passed grupos satisfactorios."
} finally {
	foreach ($client in $clients) { $client.Dispose() }
	if ($service) {
		if (!$service.HasExited) { $service.Kill(); $service.WaitForExit() }
		$apiOutput = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
		if ($apiOutput -match 'fail:|Unhandled exception|SqlException') { Write-Host "Salida de error de API:`n$apiOutput" }
		$service.Dispose()
	}
	if ($preparingDatabase -and $db -match '^ConectaServicios_Prueba_[0-9a-f]{32}$') {
		$cleanup = "IF DB_ID(N'$db') IS NOT NULL EXEC(N'IF EXISTS (SELECT 1 FROM [$db].sys.extended_properties WHERE class=0 AND name=N''ConectaServicios.Demo'' AND CONVERT(nvarchar(10),value)=N''1'') DROP DATABASE [$db]')"
		& $sqlcmd @options -d master -Q $cleanup
		if ($LASTEXITCODE -ne 0) { Write-Warning "La base temporal $db requiere limpieza." }
	}
}
