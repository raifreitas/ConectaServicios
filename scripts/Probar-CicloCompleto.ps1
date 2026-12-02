[CmdletBinding()]
param([switch] $Empleados, [switch] $Mapa, [string] $Servidor = 'localhost')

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

function Send($client, [string] $method, [string] $route, $data = $null) {
	$request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), $route)
	if ($null -ne $data) {
		$request.Content = [Net.Http.StringContent]::new(($data | ConvertTo-Json -Depth 8 -Compress), [Text.Encoding]::UTF8, 'application/json')
	}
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

function EnviarPostsSimultaneos([Net.Http.HttpClient[]] $solicitantes, [string[]] $rutas, [hashtable[]] $cuerpos) {
    $contenidos = [System.Collections.Generic.List[Net.Http.StringContent]]::new()
    try {
        $tareas = @(for ($i=0; $i -lt $solicitantes.Count; $i++) {
            $json = $cuerpos[$i] | ConvertTo-Json -Depth 5 -Compress
            $contenido = [Net.Http.StringContent]::new($json,[Text.Encoding]::UTF8,'application/json')
            $contenidos.Add($contenido)
            $solicitantes[$i].PostAsync($rutas[$i],$contenido)
        })
        return @($tareas | ForEach-Object { $_.GetAwaiter().GetResult() })
    } finally {
        foreach ($contenido in $contenidos) { $contenido.Dispose() }
    }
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

    $profiles = @()
    foreach ($client in $clients) {
        $session = Read (Send $client POST '/api/auth/registro' @{correo=([Guid]::NewGuid().ToString('N')+'@example.invalid');contrasena='PruebaLocal123!';nombres='Prueba';apellidoPaterno='Integral';aceptaTerminos=$true;aceptaPrivacidad=$true}) 200
        $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$session.accessToken)
        $profiles += Read (Send $client GET '/api/cuenta') 200
    }
    $owner=$clients[0]; $buyer=$clients[1]; $other=$clients[2]
    $null=Read (Send $owner POST '/api/cuenta/prestador' @{tipoPrestador='EMPRESA';ruc='20000000099';razonSocial='Empresa simulada';aceptaCondicionesVendedor=$true;aceptaPublicacion=$true;aceptaPedidos=$true}) 201
    & (Join-Path $PSScriptRoot 'Iniciar-Administrador.ps1') -Servidor $Servidor -Nombre $db -CuentaId $profiles[0].cuentaId
    $null=Read (Send $owner POST "/api/administracion/solicitudes-prestador/$($profiles[0].cuentaId)/aprobar") 200
    $business=Read (Send $owner POST '/api/negocios' @{nombreComercial='Negocio integral';primeraSede=@{nombre='Principal';distritoId='160101';linea='Calle Prueba 100';ofreceDelivery=$false}}) 201
    $bid=$business.negocioId
    $sedes=@(Read (Send $owner GET "/api/negocios/$bid/sedes") 200)
    $categories=@(Read (Send $buyer GET '/api/categorias') 200)
    $category=($categories | Where-Object { $_.ambito -in @('SERVICIO','AMBOS') } | Select-Object -First 1).categoriaId
    $pcategory=(Read (Send $owner POST '/api/administracion/categorias' @{nombre='Productos de prueba';ambito='PRODUCTO'}) 201).categoriaId
    $svc=Read (Send $owner POST "/api/negocios/$bid/servicios" @{categoriaId=$category;nombre='Servicio integral';duracionMinutos=30;precio=45.50;admiteDomicilio=$true;activo=$true}) 201
    $sid=$svc.servicioId
    $prof=Read (Send $owner POST "/api/negocios/$bid/profesionales" @{nombres='Profesional';apellidoPaterno='Demo';activo=$true}) 200
    $professionalId=$prof.profesionalId
    $conCuenta=Read (Send $owner POST "/api/negocios/$bid/profesionales" @{cuentaId=$profiles[0].cuentaId;activo=$false}) 200
    $rutaProfesionales="/api/negocios/$bid/profesionales"
    $listado=@(Read (Send $owner GET $rutaProfesionales) 200)
    $vinculado=$listado | Where-Object profesionalId -eq $conCuenta.profesionalId
    $manual=$listado | Where-Object profesionalId -eq $professionalId
    $null=Read (Send $owner PUT "$rutaProfesionales/$($conCuenta.profesionalId)" @{cuentaId=$profiles[0].cuentaId;activo=$true}) 200
    $actualizado=@(Read (Send $owner GET $rutaProfesionales) 200) | Where-Object profesionalId -eq $conCuenta.profesionalId
    Check ($listado.Count -eq 2 -and $vinculado.activo -eq $false -and $vinculado.nombres -eq $profiles[0].nombres -and
        $manual.nombres -eq 'Profesional' -and $actualizado.activo) 'Profesionales: listado distingue nombres propios y de cuenta; alta inactiva y edición activa funcionan.'
    $rutaAsignaciones="$rutaProfesionales/$professionalId/servicios"
    $null=Read (Send $owner PUT "$rutaAsignaciones/$sid") 204
    $null=Read (Send $owner PUT "$rutaAsignaciones/$sid") 204
    $ajeno=Sql "SELECT TOP (1) ServicioId FROM dbo.Servicio WHERE NegocioId<>$bid ORDER BY ServicioId"
    if (!$ajeno) { throw 'La prueba requiere un servicio de otro negocio en la base temporal.' }
    $null=Read (Send $owner PUT "$rutaAsignaciones/$ajeno") 404
    $asignados=@(Read (Send $owner GET $rutaAsignaciones) 200)
    Check ($asignados.Count -eq 1 -and $asignados[0] -eq $sid) 'Profesionales: la asignación es idempotente y se rechaza un servicio real de otro negocio.'
    $fecha=[DateTime]::UtcNow.Date.AddDays(3)
    $dia=(([int]$fecha.DayOfWeek+6)%7)+1
    $hdata=@{profesionalId=$professionalId;sedeId=$sedes[0].sedeId;diaSemana=$dia;horaInicio='09:00:00';horaFin='12:00:00';vigenciaDesde=$fecha.AddDays(-14).ToString('yyyy-MM-dd')}
    $horario=Read (Send $owner POST "/api/negocios/$bid/agenda/horarios" $hdata) 200
    $hid=$horario.horarioId
    $horarioEditado=Read (Send $owner PUT "/api/negocios/$bid/agenda/horarios/$hid" $hdata) 200
    $horarios=@(Read (Send $owner GET "/api/negocios/$bid/agenda/horarios") 200)
    Check ($horarioEditado.horarioId -eq $hid -and $horarios.Count -eq 1 -and
        $horarios[0].horarioId -eq $hid -and $horarios[0].profesionalId -eq $professionalId -and
        $horarios[0].horaInicio -eq $hdata.horaInicio -and $horarios[0].horaFin -eq $hdata.horaFin) 'Agenda: la edición conserva el horario y el listado devuelve sus horas y profesional.'
    $gen=@{servicioId=$sid;desde=$fecha.ToString('yyyy-MM-dd');hasta=$fecha.ToString('yyyy-MM-dd')}
    $rutaGenerar="/api/negocios/$bid/agenda/horarios/$hid/turnos"
    $jsonGenerar=$gen | ConvertTo-Json -Compress
    $contenidosGenerar=@(1..2 | ForEach-Object {
        [Net.Http.StringContent]::new($jsonGenerar,[Text.Encoding]::UTF8,'application/json')
    })
    try {
        $tareasGenerar=@($owner.PostAsync($rutaGenerar,$contenidosGenerar[0]),$owner.PostAsync($rutaGenerar,$contenidosGenerar[1]))
        $creadosEnParalelo=@($tareasGenerar | ForEach-Object { (Read ($_.GetAwaiter().GetResult()) 200).creados } | Sort-Object)
        Check (($creadosEnParalelo -join ',') -eq '0,6') 'Agenda: dos generaciones simultáneas devuelven 0 y 6 turnos creados sin duplicarlos.'
    } finally {
        foreach($contenido in $contenidosGenerar) { $contenido.Dispose() }
    }
    $again=Read (Send $owner POST "/api/negocios/$bid/agenda/horarios/$hid/turnos" $gen) 200
    $agenda=@(Read (Send $buyer GET "/api/servicios/$sid/agenda?profesionalId=$professionalId") 200)
    Check ($again.creados -eq 0 -and $agenda.Count -eq 6 -and $agenda[0].estado -eq 'LIBRE') 'Sprint 4, prueba 1/2: profesionales con/sin cuenta, horario fijo y seis turnos de 30 minutos; generación repetible.'
    $null=Read (Send $owner POST "/api/negocios/$bid/agenda/horarios" $hdata) 409
    $null=Read (Send $other POST "/api/negocios/$bid/profesionales" @{nombres='Intruso';apellidoPaterno='Ajeno'}) 403
    $null=Read (Send $owner PUT "/api/negocios/$bid/profesionales/$professionalId/servicios/2147483647") 404
    $tid=$agenda[0].turnoId
    $null=Read (Send $owner PUT "/api/negocios/$bid/agenda/turnos/$tid/bloqueo" @{motivo='Ausencia'}) 204
    $null=Read (Send $buyer POST '/api/reservas' @{turnoId=$tid;servicioId=$sid}) 409
    $null=Read (Send $owner PUT "/api/negocios/$bid/agenda/turnos/$tid/bloqueo" @{motivo=$null}) 204
    Check $true 'Sprint 4, prueba 2/2: solapamientos, asociaciones inexistentes, permisos y bloqueo de turnos protegidos.'

    $address=Read (Send $buyer POST '/api/cuenta/direcciones' @{distritoId='160101';linea='Domicilio del cliente'}) 201
    $booking=Read (Send $buyer POST '/api/reservas' @{turnoId=$tid;servicioId=$sid;direccionId=$address.direccionId}) 201
    $edicionBloqueada=Read (Send $owner PUT "$rutaProfesionales/$professionalId" @{nombres='Profesional';apellidoPaterno='Demo';activo=$false}) 409
    $retiroBloqueado=Read (Send $owner DELETE "$rutaAsignaciones/$sid") 409
    $conservado=@(Read (Send $owner GET $rutaProfesionales) 200) | Where-Object profesionalId -eq $professionalId
    $asignadosVigentes=@(Read (Send $owner GET $rutaAsignaciones) 200)
    Check ($edicionBloqueada.detail -ceq 'Hay reservas comprometidas para este profesional.' -and
        $retiroBloqueado.detail -ceq 'Hay reservas comprometidas con esta asignación.' -and
        $conservado.activo -and $asignadosVigentes.Count -eq 1 -and $asignadosVigentes[0] -eq $sid) 'Profesionales: una reserva comprometida bloquea la edición y el retiro de la asignación con 409.'
    $null=Read (Send $buyer PUT "/api/cuenta/direcciones/$($address.direccionId)/predeterminada") 204
    $borradoBloqueado=Read (Send $buyer DELETE "/api/cuenta/direcciones/$($address.direccionId)") 409
    $direccionConservada=@(Read (Send $buyer GET '/api/cuenta/direcciones') 200) | Where-Object direccionId -eq $address.direccionId
    $reservaConDireccion=Read (Send $buyer GET "/api/reservas/$($booking.reservaId)") 200
    Check ($borradoBloqueado.detail -ceq 'La dirección está marcada como predeterminada o se usa en una reserva.' -and
        $direccionConservada.predeterminada -and $reservaConDireccion.direccionId -eq $address.direccionId) 'Direcciones: intento de borrar una dirección vinculada devuelve 409 y conserva la predeterminada y el vínculo.'
    $rid=$booking.reservaId
    $null=Read (Send $other GET "/api/reservas/$rid") 404
    $null=Read (Send $buyer PUT "/api/reservas/$rid/estado" @{estado='CONFIRMADA';version=$booking.version}) 403
    $pending=@(Read (Send $other GET "/api/servicios/$sid/agenda") 200) | Where-Object turnoId -eq $tid
    $rutaEstado="/api/reservas/$rid/estado"
    $jsonEstado=@{estado='CONFIRMADA';version=$booking.version;motivo='Confirmación de prueba'} | ConvertTo-Json -Compress
    $peticionesEstado=@(1..2 | ForEach-Object {
        $peticion=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Put,$rutaEstado)
        $peticion.Content=[Net.Http.StringContent]::new($jsonEstado,[Text.Encoding]::UTF8,'application/json')
        $peticion
    })
    try {
        $tareasEstado=@($peticionesEstado | ForEach-Object { $owner.SendAsync($_) })
        $respuestasEstado=@($tareasEstado | ForEach-Object { $_.GetAwaiter().GetResult() })
        $codigosEstado=@($respuestasEstado | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
        foreach($respuesta in $respuestasEstado) {
            if([int]$respuesta.StatusCode -eq 200) { $accepted=Read $respuesta 200 }
            else { $conflictoEstado=Read $respuesta 409 }
        }
    } finally {
        foreach($peticion in $peticionesEstado) { $peticion.Dispose() }
    }
    $versionConfirmada=Sql "SELECT CONVERT(varchar(16),CONVERT(binary(8),Version),2) FROM dbo.Reserva WHERE ReservaId=$rid"
    if (($codigosEstado -join ',') -ne '200,409' -or $conflictoEstado.detail -cne 'La reserva cambió. Consulta su versión actual.') {
        throw "Reservas: HTTP $($codigosEstado -join ','). Detalle del conflicto: $($conflictoEstado.detail)"
    }
    $versionRespuesta=[Convert]::ToHexString([Convert]::FromBase64String($accepted.version))
    Check ($accepted.estado -eq 'CONFIRMADA' -and $accepted.version -cne $booking.version -and
        $versionRespuesta -eq $versionConfirmada) "Reservas: dos cambios con la misma versión dan 200 y 409. Versión HTTP $versionRespuesta y versión SQL $versionConfirmada."
    $reservasNegocio=@(Read (Send $owner GET "/api/negocios/$bid/reservas") 200)
    $reservaNegocio=$reservasNegocio | Where-Object reservaId -eq $rid
    $negocioAjeno=Sql "SELECT NegocioId FROM dbo.Servicio WHERE ServicioId=$ajeno"
    $null=Read (Send $owner GET "/api/negocios/$negocioAjeno/reservas") 404
    $null=Read (Send $other GET "/api/negocios/$bid/reservas") 403
    Check ($reservaNegocio.estado -eq 'CONFIRMADA' -and $reservaNegocio.version -ceq $accepted.version) 'Reservas: el listado devuelve estado y versión al titular, 404 al prestador ajeno y 403 al cliente.'
    $null=Read (Send $buyer PUT "/api/reservas/$rid/estado" @{estado='CANCELADA';version=$booking.version;motivo='Vieja versión'}) 409
    $cancelled=Read (Send $buyer PUT "/api/reservas/$rid/estado" @{estado='CANCELADA';version=$accepted.version;motivo='Cambio de planes'}) 200
    $history=@(Read (Send $buyer GET "/api/reservas/$rid/historial") 200)
    Check ($history.Count -eq 3 -and $history[1].cuentaId -eq $profiles[0].cuentaId -and
        $history[1].motivo -ceq 'Confirmación de prueba' -and $history[2].cuentaId -eq $profiles[1].cuentaId -and
        $history[2].motivo -ceq 'Cambio de planes' -and $cancelled.version -cne $accepted.version) 'Reservas: el trigger registra actor y motivo de cada cambio y la cancelación devuelve una versión nueva.'
    $newBooking=Read (Send $other POST '/api/reservas' @{turnoId=$tid;servicioId=$sid}) 201
    $newId=$newBooking.reservaId
    Check ($pending.estado -eq 'PENDIENTE' -and $accepted.turnoId -eq $tid -and $booking.direccionId -eq $address.direccionId -and $newId -ne $rid -and $history.Count -eq 3 -and $history[-1].motivo -eq 'Cambio de planes' -and $history[1].cuentaId -eq $profiles[0].cuentaId) 'Sprint 5, prueba 1/2: domicilio atómico, aceptación por dueño, versión e historial; cancelación libera el mismo turno.'
    $null=Read (Send $other POST '/api/reservas' @{turnoId=$agenda[1].turnoId;servicioId=$sid;direccionId=$address.direccionId}) 404
    $rejected=Read (Send $owner PUT "/api/reservas/$newId/estado" @{estado='RECHAZADA';version=$newBooking.version;motivo='No disponible'}) 200
    $tasks=@()
    foreach ($client in @($buyer,$other)) {
        $content=[Net.Http.StringContent]::new((@{turnoId=$tid;servicioId=$sid}|ConvertTo-Json),[Text.Encoding]::UTF8,'application/json')
        $tasks += $client.PostAsync('/api/reservas',$content)
    }
    $responses=@($tasks | ForEach-Object {$_.GetAwaiter().GetResult()})
    $codes=@($responses | ForEach-Object {[int]$_.StatusCode} | Sort-Object)
    foreach ($response in $responses) { $null=Read $response @(201,409) }
    Check (($codes -join ',') -eq '201,409' -and $rejected.estado -eq 'RECHAZADA') 'Sprint 5, prueba 2/2: rechazo libera; dos clientes simultáneos obtienen 201/409 y se rechaza domicilio ajeno.'

    $null=Read (Send $buyer POST "/api/reservas/$rid/valoracion" @{calificacion=5;comentario='Todavía no'}) 409
    $forRating=Read (Send $buyer POST '/api/reservas' @{turnoId=$agenda[2].turnoId;servicioId=$sid}) 201
    $ratingId=$forRating.reservaId
    $forRating=Read (Send $owner PUT "/api/reservas/$ratingId/estado" @{estado='CONFIRMADA';version=$forRating.version}) 200
    $null=Read (Send $buyer POST "/api/reservas/$ratingId/valoracion" @{calificacion=5}) 409
    $null=Read (Send $other POST "/api/reservas/$ratingId/valoracion" @{calificacion=5}) 404
    Check $true 'Sprint 6, prueba 1/2: solo el titular puede valorar y únicamente tras la atención.'
    # Simular el paso de una semana solamente en esta base temporal; conservar día, duración y horario.
    $null=Sql "BEGIN TRANSACTION; DISABLE TRIGGER dbo.TR_Turno_Agenda ON dbo.Turno; UPDATE dbo.Turno SET FechaHoraInicioUtc=DATEADD(day,-7,FechaHoraInicioUtc),FechaHoraFinUtc=DATEADD(day,-7,FechaHoraFinUtc) WHERE TurnoId=$($agenda[2].turnoId); ENABLE TRIGGER dbo.TR_Turno_Agenda ON dbo.Turno; COMMIT;"
    $attended=Read (Send $owner PUT "/api/reservas/$ratingId/estado" @{estado='ATENDIDA';version=$forRating.version}) 200
    $null=Read (Send $buyer POST "/api/reservas/$ratingId/valoracion" @{calificacion=5;comentario='Servicio excelente'}) 201
    $null=Read (Send $buyer POST "/api/reservas/$ratingId/valoracion" @{calificacion=4}) 409
    $ratings=Read (Send $other GET "/api/valoraciones?servicioId=$sid") 200
    Check ($ratings.total -eq 1 -and $ratings.promedio -eq 5) 'Sprint 6, prueba 2/2: atención, valoración única y promedio público sin datos del cliente.'
    $ratingsNegocio=Read (Send $other GET "/api/valoraciones?negocioId=$bid") 200
    $ratingsPaginaVacia=Read (Send $other GET "/api/valoraciones?servicioId=$sid&pagina=2") 200
    Check ($ratings.items.Count -eq 1 -and $ratingsNegocio.total -eq 1 -and
        $ratingsNegocio.items[0].comentario -eq 'Servicio excelente' -and
        $ratings.items[0].PSObject.Properties.Name.Count -eq 3 -and
        $ratings.items[0].PSObject.Properties.Name -contains 'fechaValoracionUtc' -and
        $ratingsPaginaVacia.total -eq 1 -and $ratingsPaginaVacia.promedio -eq 5 -and $ratingsPaginaVacia.items.Count -eq 0) 'Valoraciones: filtro por negocio, página vacía con total y promedio y proyección sin datos de identidad.'

    $pdata=@{categoriaId=$pcategory;nombre='Producto integral';precio=12.50;controlaStock=$true;stockDisponible=1;activo=$true}
    $product=Read (Send $owner POST "/api/negocios/$bid/productos" $pdata) 200
    $productId=$product.productoId
    $catalogoProductos=Read (Send $buyer GET "/api/productos?buscar=Producto%20integral&negocioId=$bid") 200
    $productosPropios=@(Read (Send $owner GET "/api/negocios/$bid/productos") 200)
    Check ($catalogoProductos.total -eq 1 -and $catalogoProductos.items[0].productoId -eq $productId -and
        $productosPropios.Count -eq 1 -and $productosPropios[0].stockDisponible -eq 1) 'Producto-catálogo: búsqueda pública y listado propio devuelven el producto y su stock inicial.'
    $pedidosEnCompetencia=@(1..2 | ForEach-Object {
        @{negocioId=$bid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$productId;cantidad=1})}
    })
    $responses=@(EnviarPostsSimultaneos @($buyer,$other) @('/api/reservas-productos','/api/reservas-productos') $pedidosEnCompetencia)
    $codes=@($responses | ForEach-Object {[int]$_.StatusCode} | Sort-Object)
    foreach ($response in $responses) {
        if ([int]$response.StatusCode -eq 201) { $order=Read $response 201 }
        else { $sinStock=Read $response 409 }
    }
    if (($codes -join ',') -ne '201,409') { throw "Última unidad: HTTP $($codes -join ','). Se esperaba 201,409." }
    $stock=Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId"
    $oid=$order.reservaProductoId
    $clavesCompetencia=($pedidosEnCompetencia | ForEach-Object { "'$($_.claveOperacion)'" }) -join ','
    $filasCompetencia=Sql "SELECT CONCAT((SELECT COUNT(*) FROM dbo.ReservaProducto WHERE ClaveOperacion IN ($clavesCompetencia)),',',
        (SELECT COUNT(*) FROM dbo.DetalleReservaProducto WHERE ReservaProductoId=$oid AND ProductoId=$productId AND Cantidad=1 AND StockDescontado=1),',',
        (SELECT COUNT(*) FROM dbo.HistorialReservaProducto WHERE ReservaProductoId=$oid AND Estado='RESERVADA'))"
    $agotado='Producto no disponible o stock insuficiente.'
    $pedidoAgotado=@{negocioId=$bid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$productId;cantidad=1})}
    $sinCompetencia=Read (Send $buyer POST '/api/reservas-productos' $pedidoAgotado) 409
    Check ($stock -eq '0' -and $filasCompetencia -eq '1,1,1' -and $order.estado -eq 'RESERVADA' -and
        $sinStock.detail -ceq $agotado -and $sinCompetencia.detail -ceq $agotado) "Sprint 7, prueba 1/2: última unidad HTTP 201/409, stock SQL $stock y filas de pedido/detalle/historial $filasCompetencia. Conflicto concurrente: $($sinStock.detail)"
    $sinControl=$pdata.Clone()
    $sinControl.controlaStock=$false
    $sinControl.stockDisponible=$null
    $edicionStock=Read (Send $owner PUT "/api/negocios/$bid/productos/$productId" $sinControl) 409
    $conservado=@(Read (Send $owner GET "/api/negocios/$bid/productos") 200) | Where-Object productoId -eq $productId
    Check ($edicionStock.detail -ceq 'Hay reservas de producto pendientes de entrega.' -and
        $conservado.controlaStock -and $conservado.stockDisponible -eq 0) 'Producto-catálogo: un pedido pendiente bloquea el cambio de control de stock con 409 y conserva las existencias.'
    $body=@{estado='CANCELADA';version=$order.version;motivo='Cancelar producto'}
    $cancel=Read (Send $owner PUT "/api/reservas-productos/$oid/estado" $body) 200
    $null=Read (Send $owner PUT "/api/reservas-productos/$oid/estado" $body) 200
    $badOrder=@{negocioId=$bid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$productId;cantidad=1},@{productoId=2147483647;cantidad=1})}
    $null=Read (Send $buyer POST '/api/reservas-productos' $badOrder) 409
    $stock=Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId"
    $cancelaciones=Sql "SELECT COUNT(*) FROM dbo.HistorialReservaProducto WHERE ReservaProductoId=$oid AND Estado='CANCELADA'"
    $pedidoInvalido=Sql "SELECT COUNT(*) FROM dbo.ReservaProducto WHERE ClaveOperacion='$($badOrder.claveOperacion)'"
    $versionCancelada=Sql "SELECT CONVERT(varchar(16),CONVERT(binary(8),Version),2) FROM dbo.ReservaProducto WHERE ReservaProductoId=$oid"
    Check ($stock -eq '1' -and $cancelaciones -eq '1' -and $pedidoInvalido -eq '0' -and
        $cancel.version -cne $order.version -and [Convert]::ToHexString([Convert]::FromBase64String($cancel.version)) -eq $versionCancelada) 'Sprint 7, prueba 2/2: cancelación devuelve la versión persistida y restituye stock una vez. El pedido inválido revierte el descuento y el alta.'

    $orderData=@{negocioId=$bid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$productId;cantidad=1})}
    $responses=@(EnviarPostsSimultaneos @($buyer,$buyer) @('/api/reservas-productos','/api/reservas-productos') @($orderData,$orderData))
    $codes=@($responses | ForEach-Object {[int]$_.StatusCode} | Sort-Object)
    if (($codes -join ',') -ne '200,201') {
        $body = ($responses | Where-Object { [int]$_.StatusCode -ge 400 } |
            ForEach-Object { $_.Content.ReadAsStringAsync().GetAwaiter().GetResult() }) -join ' '
        foreach ($response in $responses) { $response.Dispose() }
        throw "Misma ClaveOperacion: HTTP $($codes -join ','). Se esperaba 200,201. $body"
    }
    foreach ($response in $responses) {
        if ([int]$response.StatusCode -eq 201) { $order=Read $response 201 }
        else { $retry=Read $response 200 }
    }
    $pedidoDistinto=$orderData.Clone()
    $pedidoDistinto.productos=@(@{productoId=$productId;cantidad=2})
    $null=Read (Send $buyer POST '/api/reservas-productos' $pedidoDistinto) 409
    $orderId=$order.reservaProductoId
    $stock=Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$productId"
    $filasReintento=Sql "SELECT CONCAT((SELECT COUNT(*) FROM dbo.ReservaProducto WHERE ClaveOperacion='$($orderData.claveOperacion)'),',',
        (SELECT COUNT(*) FROM dbo.DetalleReservaProducto WHERE ReservaProductoId=$orderId AND ProductoId=$productId AND Cantidad=1 AND StockDescontado=1),',',
        (SELECT COUNT(*) FROM dbo.HistorialReservaProducto WHERE ReservaProductoId=$orderId AND Estado='RESERVADA'))"
    Check ($orderId -eq $retry.reservaProductoId -and $order.version -ceq $retry.version -and $stock -eq '0' -and
        $filasReintento -eq '1,1,1') "Pedidos: misma ClaveOperacion concurrente devuelve 201/200 con el mismo ID y versión. Cuerpo distinto recibe 409. Stock SQL $stock y filas de pedido/detalle/historial $filasReintento."

    $detallePedido=Read (Send $buyer GET "/api/reservas-productos/$orderId") 200
    $pedidoPropio=@(Read (Send $buyer GET '/api/reservas-productos') 200) | Where-Object reservaProductoId -eq $orderId
    $pedidoNegocio=@(Read (Send $owner GET "/api/negocios/$bid/reservas-productos") 200) | Where-Object reservaProductoId -eq $orderId
    $null=Read (Send $other GET "/api/reservas-productos/$orderId") 404
    $null=Read (Send $buyer GET "/api/negocios/$bid/reservas-productos") 403
    Check ($detallePedido.reserva.version -ceq $order.version -and $detallePedido.reserva.total -eq 12.50 -and
        $detallePedido.productos.Count -eq 1 -and $detallePedido.productos[0].productoId -eq $productId -and
        $detallePedido.productos[0].precioUnitario -eq 12.50 -and $detallePedido.productos[0].cantidad -eq 1 -and
        $pedidoPropio.version -ceq $order.version -and $pedidoNegocio.version -ceq $order.version) 'Pedidos: detalle con precio histórico, listados de cliente y negocio con versión actual y permisos conservados.'

    $payData=@{reservaId=$ratingId;metodoPago='YAPE';claveOperacion=[Guid]::NewGuid().ToString()}
    $responses=@(EnviarPostsSimultaneos @($buyer,$buyer) @('/api/pagos','/api/pagos') @($payData,$payData))
    $codes=@($responses | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
    if (($codes -join ',') -ne '200,201') { throw "Alta de pago duplicada: HTTP $($codes -join ','). Se esperaba 200,201." }
    foreach ($response in $responses) {
        if ([int]$response.StatusCode -eq 201) { $pay=Read $response 201 }
        else { $retry=Read $response 200 }
    }
    $paymentId=$pay.pagoId
    $payDifferent=$payData.Clone(); $payDifferent.metodoPago='PLIN'
    $null=Read (Send $buyer POST '/api/pagos' $payDifferent) 409
    $filasClave=Sql "SELECT COUNT(*) FROM dbo.Pago WHERE ClaveOperacion='$($payData.claveOperacion)'"
    Check ($retry.pagoId -eq $paymentId -and $filasClave -eq '1') 'Pagos por ClaveOperacion: HTTP 201/200 con el mismo ID, 409 con otro método y una fila en SQL.'
    $null=Read (Send $other GET "/api/pagos/$paymentId") 404
    $tarjetaAprobada='4000 000000000001'
    $tarjetaRechazada='4000 000000000002'
    $event=@{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta=$tarjetaAprobada}
    $eventRoute="/api/pagos/$paymentId/simular"
    $null=Read (Send $owner POST $eventRoute $event) 404
    $null=Read (Send $other POST $eventRoute $event) 404
    $null=Read (Send $buyer POST $eventRoute @{eventoId=$event.eventoId;resultado='APROBADO'}) 400
    $null=Read (Send $buyer POST $eventRoute @{eventoId=$event.eventoId;numeroTarjeta='4000 000000000003'}) 400
    $estadoInvalidos=Sql "SELECT CONCAT(p.Estado,',',COUNT(e.EventoId)) FROM dbo.Pago p LEFT JOIN dbo.EventoPago e ON p.PagoId=e.PagoId WHERE p.PagoId=$paymentId GROUP BY p.Estado"
    Check ($estadoInvalidos -eq 'PENDIENTE,0') 'Pago con tarjeta: solo el comprador puede enviar el pago. Resultado sin tarjeta y tarjeta desconocida devuelven 400 sin evento ni cambio de estado.'
    $approvals=@(EnviarPostsSimultaneos @($buyer,$buyer) @($eventRoute,$eventRoute) @($event,$event) | ForEach-Object { Read $_ 200 })
    $differentEvent=$event.Clone(); $differentEvent.numeroTarjeta=$tarjetaRechazada
    $null=Read (Send $buyer POST $eventRoute $differentEvent) 409
    $events=@(Read (Send $owner GET "/api/pagos/$paymentId/eventos") 200)
    $estadoEvento=Sql "SELECT CONCAT(p.Estado,',',COUNT(e.EventoId)) FROM dbo.Pago p LEFT JOIN dbo.EventoPago e ON p.PagoId=e.PagoId WHERE p.PagoId=$paymentId GROUP BY p.Estado"
    Check ($approvals.Count -eq 2 -and @($approvals | Where-Object { $_.estado -eq 'APROBADO' -and $_.monto -eq 45.50 -and $_.simulado }).Count -eq 2 -and
        $events.Count -eq 1 -and $events[0].eventoId -eq $event.eventoId -and $events[0].cuentaId -eq $profiles[1].cuentaId -and
        $approvals[0].referenciaPasarela -ceq ('SIM-' + ([Guid]$event.eventoId).ToString('N')) -and
        $estadoEvento -eq 'APROBADO,1') 'Sprint 8, prueba 1/2: tarjeta de aprobación con EventoId simultáneo da 200/200, un evento en SQL, referencia sin número de tarjeta y 409 si se reusa con tarjeta de rechazo. Se conserva el precio histórico.'
    $payProduct=Read (Send $buyer POST '/api/pagos' @{reservaProductoId=$order.reservaProductoId;metodoPago='TARJETA';claveOperacion=[Guid]::NewGuid().ToString()}) 201
    $ppid=$payProduct.pagoId
    $rechazo=Read (Send $buyer POST "/api/pagos/$ppid/simular" @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta=$tarjetaRechazada}) 200
    $eventosRechazo=@(Read (Send $buyer GET "/api/pagos/$ppid/eventos") 200)
    Check ($rechazo.estado -ceq 'RECHAZADO' -and $eventosRechazo.Count -eq 1 -and $eventosRechazo[0].resultado -ceq 'RECHAZADO') 'Pago con tarjeta: el servidor rechaza el número de prueba de rechazo y registra un evento RECHAZADO.'
    $intentos=@(foreach ($metodo in @('PLIN','TRANSFERENCIA')) {
        Read (Send $buyer POST '/api/pagos' @{reservaProductoId=$orderId;metodoPago=$metodo;claveOperacion=[Guid]::NewGuid().ToString()}) 201
    })
    $rutasIntentos=@($intentos | ForEach-Object { "/api/pagos/$($_.pagoId)/simular" })
    $eventosIntentos=@(1..2 | ForEach-Object { @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta=$tarjetaAprobada} })
    $responses=@(EnviarPostsSimultaneos @($buyer,$buyer) $rutasIntentos $eventosIntentos)
    $codes=@($responses | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
    if (($codes -join ',') -ne '200,409') { throw "Intentos del mismo origen: HTTP $($codes -join ','). Se esperaba 200,409." }
    foreach ($response in $responses) {
        if ([int]$response.StatusCode -eq 200) { $paymentWinner=Read $response 200 }
        else { $null=Read $response 409 }
    }
    $ppid=$paymentWinner.pagoId
    $perdedor=($intentos | Where-Object pagoId -ne $ppid).pagoId
    $estadoIntentos=Sql "SELECT CONCAT((SELECT COUNT(*) FROM dbo.Pago WHERE ReservaProductoId=$orderId AND Estado='APROBADO'),',',
        (SELECT Estado FROM dbo.Pago WHERE PagoId=$perdedor),',',
        (SELECT COUNT(*) FROM dbo.EventoPago WHERE PagoId=$ppid AND Resultado='APROBADO'),',',
        (SELECT COUNT(*) FROM dbo.EventoPago WHERE PagoId=$perdedor))"
    Check ($estadoIntentos -eq '1,PENDIENTE,1,0') 'Pagos del mismo origen: HTTP 200/409, un aprobado con un evento y otro pendiente sin evento en SQL.'
    $null=Read (Send $buyer POST "/api/pagos/$ppid/reembolso" @{motivo='Intento sin permiso'}) 403
    $refundRoute="/api/pagos/$ppid/reembolso"
    $refundBody=@{motivo='Reembolso de demostración'}
    $refunds=@(EnviarPostsSimultaneos @($owner,$owner) @($refundRoute,$refundRoute) @($refundBody,$refundBody) |
        ForEach-Object { Read $_ 200 })
    $refund=Read (Send $owner GET $refundRoute) 200
    $estadoReembolso=Sql "SELECT CONCAT(p.Estado,',',COUNT(r.ReembolsoId)) FROM dbo.Pago p LEFT JOIN dbo.Reembolso r ON r.PagoId=p.PagoId WHERE p.PagoId=$ppid GROUP BY p.Estado"
    Check ($refund.monto -eq 12.50 -and $refunds.Count -eq 2 -and $refunds[0].reembolsoId -eq $refund.reembolsoId -and
        $refunds[1].reembolsoId -eq $refund.reembolsoId -and $estadoReembolso -eq 'REEMBOLSADO,1') 'Sprint 8, prueba 2/2: reembolso concurrente da 200/200 con el mismo ID, un reembolso en SQL y monto completo.'

    $receiptData=@{serie='B001';receptorTipoDocumento='DNI';receptorNumeroDocumento='12345678';receptorNombre='Cliente de prueba'}
    $null=Read (Send $owner POST "/api/pagos/$ppid/comprobante" $receiptData) 409
    $null=Read (Send $buyer POST "/api/pagos/$paymentId/comprobante" $receiptData) 403
    $payProduct=Read (Send $buyer POST '/api/pagos' @{reservaProductoId=$order.reservaProductoId;metodoPago='YAPE';claveOperacion=[Guid]::NewGuid().ToString()}) 201
    $ppid=$payProduct.pagoId
    $null=Read (Send $buyer POST "/api/pagos/$ppid/simular" @{eventoId=[Guid]::NewGuid().ToString();numeroTarjeta=$tarjetaAprobada}) 200
    $invalid=$receiptData.Clone(); $invalid.serie='F001'
    $null=Read (Send $owner POST "/api/pagos/$ppid/comprobante" $invalid) 400
    $receiptRoute="/api/pagos/$paymentId/comprobante"
    $receiptRoute2="/api/pagos/$ppid/comprobante"
    $responses=@(EnviarPostsSimultaneos @($owner,$owner,$owner) @($receiptRoute,$receiptRoute,$receiptRoute2) @($receiptData,$receiptData,$receiptData))
    $codes=@($responses[0..1] | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
    if (($codes -join ',') -ne '200,201') { throw "Emisión del mismo pago: HTTP $($codes -join ','). Se esperaba 200,201." }
    $receipts=@($responses[0..1] | ForEach-Object { Read $_ @(200,201) })
    $receipt=$receipts[0]
    $receipt2=Read $responses[2] 201
    $differentReceipt=$receiptData.Clone(); $differentReceipt.receptorNombre='Otro receptor'
    $null=Read (Send $owner POST $receiptRoute $differentReceipt) 409
    $null=Read (Send $other GET $receiptRoute) 404
    $receiptGet=Read (Send $buyer GET $receiptRoute) 200
    Check ($receipt.simulado -and $receipt.aviso -like '*SIN VALIDEZ*' -and $receiptGet.comprobanteId -eq $receipt.comprobanteId -and
        $receiptGet.tipoComprobante -eq 'BOLETA' -and $receiptGet.fechaEmisionUtc -eq $receipt.fechaEmisionUtc -and
        $receipts[1].comprobanteId -eq $receipt.comprobanteId) 'Sprint 9, prueba 1/2: emisión simultánea del mismo pago da 201/200 con el mismo ID. Consulta privada y simulada conservada.'
    $correlativos=@(@($receipt.correlativo,$receipt2.correlativo) | Sort-Object)
    $min=$correlativos[0]; $max=$correlativos[1]
    $filasComprobantes=Sql "SELECT CONCAT(COUNT(*),',',COUNT(DISTINCT PagoId),',',MIN(Correlativo),',',MAX(Correlativo)) FROM dbo.ComprobanteTributario
        WHERE PagoId IN ($paymentId,$ppid) AND Serie='$($receipt.serie)' AND EmisorRuc='$($receipt.emisorRuc)'"
    Check ($receipt2.comprobanteId -ne $receipt.comprobanteId -and $max -eq ($min+1) -and
        $filasComprobantes -eq "2,2,$min,$max") "Sprint 9, prueba 2/2: dos pagos del mismo emisor y serie obtuvieron HTTP 201 y correlativos consecutivos $min y $max en SQL."

    $live=Read (Send $buyer GET '/health/live') 200
    $ready=Read (Send $buyer GET '/health/ready') 200
    $openapi=Read (Send $buyer GET '/openapi/v1.json') 200
    $html=Send $buyer GET '/swagger/index.html'
    $swaggerCode=[int]$html.StatusCode; $html.Dispose()
    $allPayments=@(Read (Send $buyer GET '/api/pagos') 200)
    $null=Read (Send $owner POST "/api/negocios/$bid/productos" @{categoriaId=$null;nombre='Inválido'}) 400
    $watch=[Diagnostics.Stopwatch]::StartNew()
    1..20 | ForEach-Object { $null=Read (Send $buyer GET "/api/servicios/$sid/agenda") 200 }
    $watch.Stop()
    Write-Host ('Agenda local, promedio de 20 consultas: {0:N1} ms.' -f ($watch.Elapsed.TotalMilliseconds/20))
    $operationCount=0
    foreach ($path in $openapi.paths.PSObject.Properties) {
        $operationCount+=@($path.Value.PSObject.Properties | Where-Object Name -in @('get','post','put','delete','patch')).Count
    }
    Write-Host "OpenAPI: $operationCount operaciones."
    Check ($ready.esquema -eq '008' -and $swaggerCode -eq 200 -and $allPayments.Count -eq 5 -and $null -ne $openapi.paths.'/api/pagos/{id}/simular'.post.security -and $null -ne $openapi.paths.'/api/servicios/{id}/agenda'.get) 'Sprint 10, prueba 1/2: salud, conexión al esquema, Swagger y contratos públicos/protegidos.'
    $tablas=Sql "SELECT STRING_AGG(CONVERT(nvarchar(128),name),',') WITHIN GROUP (ORDER BY name) FROM sys.tables WHERE SCHEMA_NAME(schema_id)='dbo'"
    Write-Host "Tablas dbo: $tablas"
    if ($Empleados) { . (Join-Path $PSScriptRoot 'Casos-Empleados.ps1') }
    if ($Mapa) { . (Join-Path $PSScriptRoot 'Casos-Mapa.ps1') }
    $inconsistent=Sql "SELECT (SELECT COUNT(*) FROM dbo.Producto WHERE StockDisponible<0)+(SELECT COUNT(*) FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)+(SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)+(SELECT COUNT(*) FROM sys.triggers WHERE is_disabled=1)"
    $null=Sql 'DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS;'
    $null=Read (Send $owner PUT "/api/reservas-productos/$($order.reservaProductoId)/estado" @{estado='ENTREGADA';version=$order.version}) 200
    $null=Read (Send $owner POST "/api/pagos/$paymentId/reembolso" @{motivo='Demostración conserva comprobante'}) 200
    $preserved=Read (Send $buyer GET "/api/pagos/$paymentId/comprobante") 200
    $contarCobros="SELECT CONCAT((SELECT COUNT(*) FROM dbo.Pago),',',(SELECT COUNT(*) FROM dbo.EventoPago),',',
        (SELECT COUNT(*) FROM dbo.Reembolso),',',(SELECT COUNT(*) FROM dbo.ComprobanteTributario))"
    $cobrosAntes=Sql $contarCobros
    # Reiniciar la API con la simulación deshabilitada y usar las mismas cuentas autorizadas.
    $service.Kill(); $service.WaitForExit()
    $apiFirst=$stdout.GetAwaiter().GetResult()+$stderr.GetAwaiter().GetResult()
    $service.Dispose()
    $start.EnvironmentVariables['Simulacion__Habilitada']='false'
    $service=[Diagnostics.Process]::Start($start)
    $stdout=$service.StandardOutput.ReadToEndAsync(); $stderr=$service.StandardError.ReadToEndAsync()
    $responded=$false
    for ($attempt=0;$attempt -lt 30;$attempt++) {
        try { $null=Read (Send $buyer GET '/health/ready') 200; $responded=$true; break }
        catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 300 }
    }
    if (!$responded) { throw 'No arrancó la API con simulación deshabilitada.' }
    $payDisabled=$payData.Clone(); $payDisabled.claveOperacion=[Guid]::NewGuid().ToString()
    $denegaciones=@(
        @{cliente=$buyer;ruta='/api/pagos';datos=$payDisabled}
        @{cliente=$buyer;ruta=$eventRoute;datos=$event}
        @{cliente=$owner;ruta="/api/pagos/$paymentId/reembolso";datos=$refundBody}
        @{cliente=$owner;ruta=$receiptRoute;datos=$receiptData}
    )
    foreach ($denegacion in $denegaciones) {
        $noSimulado=Read (Send $denegacion.cliente POST $denegacion.ruta $denegacion.datos) 403
        if ($noSimulado.detail -cne 'La simulación local está deshabilitada.') {
            throw "POST $($denegacion.ruta) devolvió 403 sin el mensaje de SoloSimulacion."
        }
        Write-Host "SoloSimulacion, configuración=false: POST $($denegacion.ruta) -> 403 ($($noSimulado.detail))"
    }
    foreach ($consulta in @('/api/pagos',"/api/pagos/$paymentId","/api/pagos/$paymentId/eventos","/api/pagos/$paymentId/reembolso",$receiptRoute)) {
        $null=Read (Send $buyer GET $consulta) 200
    }
    $cobrosDespues=Sql $contarCobros
    Check ($cobrosAntes -eq $cobrosDespues) 'SoloSimulacion: cuatro POST devuelven 403 con el mensaje del filtro, los cinco GET devuelven 200 y las tablas conservan sus conteos.'
    Check ($inconsistent -eq '0' -and $preserved.comprobanteId -eq $receipt.comprobanteId) 'Sprint 10, prueba 2/2: recorrido completo, integridad SQL y comprobante histórico tras el reembolso.'
    Write-Host "Sprints 4 a 10 verificados: $script:passed grupos satisfactorios."
} finally {
	foreach ($client in $clients) { $client.Dispose() }
	if ($service) {
		if (!$service.HasExited) { $service.Kill(); $service.WaitForExit() }
		$apiOutput = $apiFirst + $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        $logFolder=Join-Path $repo 'artifacts'
        $null=New-Item -ItemType Directory -Force -Path $logFolder
        Set-Content (Join-Path $logFolder 'ciclo-api.log') -Value $apiOutput -Encoding utf8
        if ($apiOutput -match 'Request finished[^\r\n]* - 500 ') { Write-Warning 'Hubo HTTP 500: revisar artifacts/ciclo-api.log.' }
		$service.Dispose()
	}
	if ($preparingDatabase -and $db -match '^ConectaServicios_Prueba_[0-9a-f]{32}$') {
		$cleanup = "IF DB_ID(N'$db') IS NOT NULL EXEC(N'IF EXISTS (SELECT 1 FROM [$db].sys.extended_properties WHERE class=0 AND name=N''ConectaServicios.Demo'' AND CONVERT(nvarchar(10),value)=N''1'') DROP DATABASE [$db]')"
		& $sqlcmd @options -d master -Q $cleanup
		if ($LASTEXITCODE -ne 0) { Write-Warning "La base temporal $db requiere limpieza." }
	}
}



