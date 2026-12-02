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
    $clients = @(1..6 | ForEach-Object {
        $client = [Net.Http.HttpClient]::new()
        $client.BaseAddress = [Uri]$url
        $client.Timeout = [TimeSpan]::FromSeconds(20)
        $client
    })
    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($service.HasExited) { throw "La API terminó durante el arranque. $($stderr.Result)" }
        try {
            $response = Send $clients[0] GET '/api/servicios'
            $null = Read $response 200
            $ready = $true
            break
        } catch [Net.Http.HttpRequestException] { Start-Sleep -Milliseconds 500 }
    }
    if (!$ready) { throw 'La API no respondió a tiempo.' }
    foreach ($route in @('/api/cuenta','/api/cuenta/prestador','/api/reservas','/api/administracion/administradores')) {
        $null = Read (Send $clients[0] GET $route) 401
    }
    Check $true 'Las rutas privadas exigen autenticación (401).'

    $sinAceptarCorreo = [Guid]::NewGuid().ToString('N') + '@example.invalid'
    $null = Read (Send $clients[0] POST '/api/auth/registro' @{correo=$sinAceptarCorreo;contrasena='PruebaLocal123!';nombres='Sin';apellidoPaterno='Aceptar'}) 400
    Check ((Sql "SELECT COUNT(*) FROM dbo.Cuenta WHERE Correo='$sinAceptarCorreo'") -eq '0') 'El registro sin términos ni privacidad no crea cuenta.'

    $credentials = @()
    $profiles = @()
    foreach ($client in $clients) {
        $email = [Guid]::NewGuid().ToString('N') + '@example.invalid'
        $password = [Guid]::NewGuid().ToString('N') + 'aB!7'
        $credentials += @{ correo=$email; contrasena=$password }
        $session = Read (Send $client POST '/api/auth/registro' @{
            correo=$email; contrasena=$password; nombres='Prueba'; apellidoPaterno='Cuentas'; esAdministrador=$true; aceptaTerminos=$true; aceptaPrivacidad=$true
        }) 200
        $client.DefaultRequestHeaders.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$session.accessToken)
        $profiles += Read (Send $client GET '/api/cuenta') 200
    }
    Check ($profiles[0].esCliente -and !$profiles[0].esAdministrador -and !$profiles[0].esPrestador) 'Registro crea cliente sin permitir autoasignar privilegios.'
    Check ((Sql "SELECT COUNT(*) FROM dbo.AceptacionCuenta WHERE CuentaId=$($profiles[0].cuentaId) AND Tipo LIKE 'CLIENTE_%'") -eq '2') 'El alta de cliente guarda dos aceptaciones con fecha y versión.'
    Check (!$profiles[0].PSObject.Properties['contrasenaHash']) 'La consulta del perfil excluye el hash de contraseña.'
    $null = Read (Send $clients[0] GET '/api/cuenta/prestador') 403
    $null = Read (Send $clients[0] GET '/api/administracion/administradores') 403
    $null = Read (Send $clients[0] POST '/api/administracion/administradores' @{ cuentaId=$profiles[0].cuentaId }) 403
    Check $true 'Cliente recibe 403 en operaciones de prestador y administrador.'

    $edit = @{ correo=$credentials[0].correo; nombres='Perfil editado'; apellidoPaterno='Prueba'; apellidoMaterno='Uno'; telefono='+51999999999';
        cuentaId=$profiles[1].cuentaId; estado='BAJA'; esAdministrador=$true }
    $updated = Read (Send $clients[0] PUT '/api/cuenta' $edit) 200
    $other = Read (Send $clients[1] GET '/api/cuenta') 200
    Check ($updated.cuentaId -eq $profiles[0].cuentaId -and $updated.nombres -eq 'Perfil editado' -and $updated.estado -eq 'ACTIVA' -and !$updated.esAdministrador -and $other.nombres -eq 'Prueba') 'Editar perfil modifica solo al titular y excluye estado y permisos.'
    $edit.telefono = 'incorrecto'
    $null = Read (Send $clients[0] PUT '/api/cuenta' $edit) 400
    $edit.telefono = $null
    $edit.correo = $credentials[1].correo
    $null = Read (Send $clients[0] PUT '/api/cuenta' $edit) 409
    $edit.correo = 'correo-invalido'
    $null = Read (Send $clients[0] PUT '/api/cuenta' $edit) 400
    $edit.correo = [Guid]::NewGuid().ToString('N') + '@example.invalid'
    $null = Read (Send $clients[0] PUT '/api/cuenta' $edit) 200
    $null = Read (Send $clients[0] POST '/api/auth/login' $credentials[0]) 401
    $credentials[0].correo = $edit.correo
    $null = Read (Send $clients[0] POST '/api/auth/login' $credentials[0]) 200
    Check $true 'Validación de perfil, correo duplicado y login con correo actualizado.'

    $independent = @{ tipoPrestador='INDEPENDIENTE'; tipoDocumento='DNI'; numeroDocumento='11112222'; aceptaCondicionesVendedor=$true; aceptaPublicacion=$true; aceptaPedidos=$true }
    $company = @{ tipoPrestador='EMPRESA'; ruc='20000000099'; razonSocial='Empresa de prueba'; aceptaCondicionesVendedor=$true; aceptaPublicacion=$true; aceptaPedidos=$true }
    $null = Read (Send $clients[0] POST '/api/cuenta/prestador' @{tipoPrestador='INDEPENDIENTE';tipoDocumento='DNI';numeroDocumento='11112222'}) 400
    Check ((Sql "SELECT COUNT(*) FROM dbo.Prestador WHERE CuentaId=$($profiles[0].cuentaId)") -eq '0') 'Sin las tres aceptaciones no se activa el vendedor.'
    $null = Read (Send $clients[0] POST '/api/cuenta/prestador' @{tipoPrestador='EMPRESA'}) 400
    $null = Read (Send $clients[0] POST '/api/cuenta/prestador' @{tipoPrestador='INDEPENDIENTE';tipoDocumento='DNI';numeroDocumento='abc'}) 400
    $provider = Read (Send $clients[0] POST '/api/cuenta/prestador' $independent) 201
    Check ((Sql "SELECT COUNT(*) FROM dbo.AceptacionCuenta WHERE CuentaId=$($profiles[0].cuentaId) AND Tipo LIKE 'VENDEDOR_%'") -eq '3') 'El alta de vendedor guarda tres aceptaciones con fecha y versión.'
    $queue = '/api/administracion/solicitudes-prestador'
    $null = Read (Send $clients[0] GET '/api/cuenta/prestador') 403
    $null = Read (Send $clients[0] GET '/api/negocios') 403
    $null = Read (Send $clients[0] GET '/api/negocios/1/agenda/horarios') 403
    $null = Read (Send $clients[0] GET $queue) 403
    $null = Read (Send $clients[0] POST "$queue/$($profiles[0].cuentaId)/aprobar") 403
    $pending = Read (Send $clients[0] GET '/api/cuenta/prestador/solicitud') 200
    $accountPending = Read (Send $clients[0] GET '/api/cuenta') 200
    Check ($provider.estadoSolicitud -eq 'PENDIENTE' -and $pending.estadoSolicitud -eq 'PENDIENTE' -and
        $accountPending.esCliente -and !$accountPending.esPrestador) 'Una solicitud pendiente conserva Cliente y bloquea permisos de titular y administración.'
    & (Join-Path $PSScriptRoot 'Iniciar-Administrador.ps1') -Servidor $Servidor -Nombre $db -CuentaId $profiles[2].cuentaId
    $queueItems = @(Read (Send $clients[2] GET $queue) 200)
    Check ($queueItems.Count -eq 1 -and $queueItems[0].perfil.cuentaId -eq $profiles[0].cuentaId) 'El administrador ve los datos de la solicitud pendiente.'
    $approved = Read (Send $clients[2] POST "$queue/$($profiles[0].cuentaId)/aprobar") 200
    Check ($approved.estadoSolicitud -eq 'APROBADO' -and $approved.fechaRevisionUtc -and
        (Sql "SELECT AdministradorRevisionId FROM dbo.Prestador WHERE CuentaId=$($profiles[0].cuentaId)") -eq "$($profiles[2].cuentaId)") 'La aprobación registra fecha UTC y administrador.'
    $null = Read (Send $clients[2] POST "$queue/$($profiles[0].cuentaId)/rechazar" @{motivo='Fuera de plazo'}) 409
    $null = Read (Send $clients[0] GET '/api/cuenta/prestador') 200
    $null = Read (Send $clients[0] GET '/api/negocios') 200
    $combined = Read (Send $clients[0] GET '/api/cuenta') 200
    Check ($combined.esCliente -and $combined.esPrestador -and $profiles[0].cuentaId -eq $combined.cuentaId) 'Una misma cuenta actúa como cliente y prestador con el token existente.'
    $null = Read (Send $clients[0] POST '/api/cuenta/prestador' $independent) 409
    $null = Read (Send $clients[1] POST '/api/cuenta/prestador' $independent) 409
    $altaEmpresa = Send $clients[1] POST '/api/cuenta/prestador' $company
    $ubicacionEmpresa = $altaEmpresa.Headers.Location
    $jsonAltaEmpresa = $altaEmpresa.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $empresaCreada = Read $altaEmpresa 201
    $null = Read (Send $clients[2] POST '/api/cuenta/prestador' $company) 409
    $aprobarEmpresa = "$queue/$($profiles[1].cuentaId)/aprobar"
    $decisiones = @($clients[2].PostAsync($aprobarEmpresa, $null), $clients[2].PostAsync($aprobarEmpresa, $null))
    $codigos = @($decisiones | ForEach-Object {
        $decision = $_.GetAwaiter().GetResult()
        try { [int]$decision.StatusCode } finally { $decision.Dispose() }
    } | Sort-Object)
    Check (($codigos -join ',') -eq '200,409') 'Dos decisiones simultáneas sobre la misma solicitud dan 200 y 409.'
    $rechazo = "$queue/$($profiles[3].cuentaId)/rechazar"
    $datosRechazo = $independent.Clone()
    $datosRechazo.numeroDocumento = '11113333'
    $null = Read (Send $clients[3] POST '/api/cuenta/prestador' $datosRechazo) 201
    $null = Read (Send $clients[2] POST $rechazo @{motivo=' '}) 400
    $null = Read (Send $clients[2] POST $rechazo @{motivo='Documento incompleto'}) 200
    $estadoRechazo = Read (Send $clients[3] GET '/api/cuenta/prestador/solicitud') 200
    $null = Read (Send $clients[3] GET '/api/negocios') 403
    Check ($estadoRechazo.estadoSolicitud -eq 'RECHAZADO' -and $estadoRechazo.motivoRevision -eq 'Documento incompleto') 'El rechazo muestra al solicitante el motivo y mantiene bloqueada la gestión.'
    $company.razonSocial = 'Empresa editada'
    $company.cuentaId = $profiles[0].cuentaId
    $editedProvider = Read (Send $clients[1] PUT '/api/cuenta/prestador' $company) 200
    $unchangedProvider = Read (Send $clients[0] GET '/api/cuenta/prestador') 200
    Check ($editedProvider.razonSocial -eq 'Empresa editada' -and $unchangedProvider.tipoPrestador -eq 'INDEPENDIENTE') 'Alta independiente y empresa, unicidad de documentos y edición privada.'
    $documentoDuplicado = Read (Send $clients[1] PUT '/api/cuenta/prestador' $independent) 409
    $empresaTrasConflicto = Read (Send $clients[1] GET '/api/cuenta/prestador') 200
    Check ($ubicacionEmpresa.OriginalString -eq '/api/cuenta/prestador/solicitud' -and
        $jsonAltaEmpresa -match '"fechaSolicitudUtc"\s*:\s*"[^"]+\+00:00"' -and
        $empresaTrasConflicto.fechaAltaUtc -eq $empresaCreada.fechaSolicitudUtc -and
        $documentoDuplicado.detail -ceq 'El perfil, documento o RUC ya está registrado.' -and
        $empresaTrasConflicto.tipoPrestador -eq 'EMPRESA' -and $empresaTrasConflicto.ruc -eq '20000000099' -and
        $empresaTrasConflicto.razonSocial -eq 'Empresa editada') 'Alta de prestador conserva Location y fecha UTC. Edición con documento duplicado devuelve 409 y conserva el perfil.'
    $null = Read (Send $clients[0] POST '/api/administracion/administradores' @{cuentaId=$profiles[0].cuentaId}) 403
    Check $true 'Ser prestador no concede permisos de administrador.'

    $null = Sql "DELETE dbo.Cliente WHERE CuentaId=$($profiles[1].cuentaId)"
    $null = Read (Send $clients[1] POST '/api/auth/login' $credentials[1]) 200
    $null = Read (Send $clients[1] GET '/api/reservas') 403
    $activacion = Send $clients[1] POST '/api/cuenta/cliente'
    $ubicacionActivacion = $activacion.Headers.Location
    $activado = Read $activacion 201
    $null = Read (Send $clients[1] GET '/api/reservas') 200
    $duplicadoCliente = Read (Send $clients[1] POST '/api/cuenta/cliente') 409
    Check ($activado.esCliente -and $activado.esPrestador -and $ubicacionActivacion.OriginalString -eq '/api/cuenta' -and
        $duplicadoCliente.detail -ceq 'La cuenta ya tiene perfil de cliente.') 'Cuenta prestadora sin Cliente inicia sesión y puede habilitar su perfil cliente. Conserva Location y el mensaje de activación duplicada.'

    $null = Sql "DELETE dbo.Cliente WHERE CuentaId=$($profiles[1].cuentaId)"
    $solicitudesCliente = @(
        $clients[1].PostAsync('/api/cuenta/cliente', $null)
        $clients[1].PostAsync('/api/cuenta/cliente', $null)
    )
    $respuestasCliente = @($solicitudesCliente | ForEach-Object { $_.GetAwaiter().GetResult() })
    try {
        $codigosCliente = @($respuestasCliente | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
        $filasCliente = Sql "SELECT COUNT(*) FROM dbo.Cliente WHERE CuentaId=$($profiles[1].cuentaId)"
        Check (($codigosCliente -join ',') -eq '201,409' -and $filasCliente -eq '1') 'Activaciones simultáneas de Cliente devuelven 201 y 409 y guardan un solo perfil.'
    } finally {
        foreach ($respuestaCliente in $respuestasCliente) { $respuestaCliente.Dispose() }
    }

    $blocked = $false
    try { & (Join-Path $PSScriptRoot 'Iniciar-Administrador.ps1') -Servidor $Servidor -Nombre $db -CuentaId $profiles[3].cuentaId }
    catch { $blocked = $true }
    Check $blocked 'La inicialización local permite únicamente el primer administrador.'
    $null = Read (Send $clients[2] GET '/api/administracion/administradores') 200
    $null = Read (Send $clients[2] POST '/api/administracion/administradores' @{cuentaId=$profiles[3].cuentaId}) 201
    $admins = @(Read (Send $clients[3] GET '/api/administracion/administradores') 200)
    $assignment = @($admins | Where-Object { $_.cuentaId -eq $profiles[3].cuentaId })[0]
    Check ($assignment.asignadoPorCuentaId -eq $profiles[2].cuentaId) 'Administrador autorizado asigna otro administrador y registra quién lo hizo.'
    $null = Read (Send $clients[2] POST '/api/administracion/administradores' @{cuentaId=$profiles[3].cuentaId}) 409
    $null = Read (Send $clients[2] POST '/api/administracion/administradores' @{cuentaId=2147483647}) 404
    $null = Read (Send $clients[2] GET '/api/administracion/administradores?pagina=0') 400
    $null = Sql "DELETE dbo.Cliente WHERE CuentaId=$($profiles[3].cuentaId)"
    $null = Read (Send $clients[3] POST '/api/auth/login' $credentials[3]) 200
    $null = Sql "DELETE dbo.Administrador WHERE CuentaId=$($profiles[3].cuentaId)"
    $null = Read (Send $clients[3] GET '/api/administracion/administradores') 403
    $null = Read (Send $clients[3] POST '/api/administracion/administradores' @{cuentaId=$profiles[1].cuentaId}) 403
    Check $true 'Login de administrador sin Cliente y revocación efectiva del listado y de la asignación con un token anterior.'

    $null = Sql "UPDATE dbo.Cuenta SET Estado='SUSPENDIDA' WHERE CuentaId=$($profiles[0].cuentaId)"
    foreach ($route in @('/api/cuenta','/api/cuenta/prestador','/api/reservas')) {
        $null = Read (Send $clients[0] GET $route) 403
    }
    $null = Read (Send $clients[0] POST '/api/auth/login' $credentials[0]) 401
    $null = Read (Send $clients[2] POST '/api/administracion/administradores' @{cuentaId=$profiles[0].cuentaId}) 404
    Check $true 'Cuenta suspendida pierde acceso y no puede recibir permisos administrativos.'

    # Ambas solicitudes compiten por el mismo documento en cuentas distintas.
    $duplicate = '{"tipoPrestador":"INDEPENDIENTE","tipoDocumento":"DNI","numeroDocumento":"77778888","aceptaCondicionesVendedor":true,"aceptaPublicacion":true,"aceptaPedidos":true}'
    $content1 = [Net.Http.StringContent]::new($duplicate, [Text.Encoding]::UTF8, 'application/json')
    $content2 = [Net.Http.StringContent]::new($duplicate, [Text.Encoding]::UTF8, 'application/json')
    try {
        $first = $clients[4].PostAsync('/api/cuenta/prestador', $content1)
        $second = $clients[5].PostAsync('/api/cuenta/prestador', $content2)
        $responses = @($first.GetAwaiter().GetResult(), $second.GetAwaiter().GetResult())
        $codes = @($responses | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
        foreach ($response in $responses) { $response.Dispose() }
        Check (($codes -join ',') -eq '201,409') 'Altas concurrentes con el mismo documento producen 201 y 409.'
    } finally { $content1.Dispose(); $content2.Dispose() }

    $estadoAntes018 = Sql "SELECT STRING_AGG(CONCAT(CuentaId,':',EstadoSolicitud), ',') WITHIN GROUP (ORDER BY CuentaId) FROM dbo.Prestador"
    & $sqlcmd @options -d $db -i (Join-Path $repo 'database/018_solicitudes_prestador.sql')
    if ($LASTEXITCODE -ne 0) { throw 'Falló la reaplicación de 018.' }
    Check ((Sql "SELECT STRING_AGG(CONCAT(CuentaId,':',EstadoSolicitud), ',') WITHIN GROUP (ORDER BY CuentaId) FROM dbo.Prestador") -eq $estadoAntes018) 'Reaplicar 018 conserva los estados pendientes, aprobados y rechazados.'

    $openapi = Read (Send $clients[2] GET '/openapi/v1.json') 200
    Check ($null -ne $openapi.paths.'/api/cuenta'.get.security[0].PSObject.Properties['Bearer'] -and $null -ne $openapi.paths.'/api/administracion/administradores'.post.security[0].PSObject.Properties['Bearer'] -and $openapi.components.securitySchemes.Bearer.scheme -eq 'bearer' -and !$openapi.paths.'/api/auth/login'.post.security) 'OpenAPI vincula las rutas protegidas al esquema Bearer y mantiene el login público.'
    Check ($openapi.paths.'/api/cuenta/prestador/solicitud'.get.security[0].PSObject.Properties['Bearer'] -and
        $openapi.paths.$queue.get.security[0].PSObject.Properties['Bearer'] -and
        $openapi.paths."$queue/{cuentaId}/aprobar".post.security[0].PSObject.Properties['Bearer'] -and
        $openapi.paths."$queue/{cuentaId}/rechazar".post.security[0].PSObject.Properties['Bearer']) 'Las cuatro rutas nuevas de solicitud y revisión aparecen en OpenAPI con Bearer.'
    $pruebaHash = Sql @"
DECLARE @id int=$($profiles[0].cuentaId);
DECLARE @correo nvarchar(254)=N'hash-vacio-$db@example.invalid';
DECLARE @anterior varbinary(255)=(SELECT CONVERT(varbinary(255),ContrasenaHash) FROM dbo.Cuenta WHERE CuentaId=@id);
IF @anterior IS NULL THROW 51000,N'Falta la cuenta de prueba para verificar el hash.',1;
DECLARE @insercion int=0,@edicion int=0;
BEGIN TRY
    INSERT dbo.Cuenta(Correo,ContrasenaHash,Nombres,ApellidoPaterno) VALUES (@correo,'',N'Cuenta',N'Prueba');
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>547 OR CHARINDEX(N'CK_Cuenta_ContrasenaHash_NoVacio',ERROR_MESSAGE())=0 THROW;
    SET @insercion=ERROR_NUMBER();
END CATCH;
BEGIN TRY
    UPDATE dbo.Cuenta SET ContrasenaHash='   ' WHERE CuentaId=@id;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>547 OR CHARINDEX(N'CK_Cuenta_ContrasenaHash_NoVacio',ERROR_MESSAGE())=0 THROW;
    SET @edicion=ERROR_NUMBER();
END CATCH;
SELECT CONCAT(@insercion,'|',@edicion,'|',CASE WHEN EXISTS (
    SELECT 1 FROM dbo.Cuenta WHERE CuentaId=@id AND CONVERT(varbinary(255),ContrasenaHash)=@anterior
) AND NOT EXISTS (SELECT 1 FROM dbo.Cuenta WHERE Correo=@correo) THEN 1 ELSE 0 END);
"@
    Check ($pruebaHash -eq '547|547|1') "CHECK del hash: INSERT vacío y UPDATE a espacios devuelven 547 y el hash anterior se conserva byte por byte. Resultado SQL: $pruebaHash."
    Check ((Sql "SELECT COUNT(*) FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1") -eq '0') 'Las restricciones CHECK siguen habilitadas y verificadas.'
    Write-Host "Sprint 1 verificado: $script:passed grupos de comprobaciones satisfactorios."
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
