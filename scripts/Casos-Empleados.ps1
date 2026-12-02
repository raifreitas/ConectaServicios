# Ejecutar mediante Probar-CicloCompleto.ps1 -Empleados: reutiliza su base efímera y limpieza.
if (!$Empleados -or $db -notmatch '^ConectaServicios_Prueba_[0-9a-f]{32}$') { throw 'Solo se permite en la base temporal del ciclo de pruebas.' }
$antesMigracion=Sql 'SELECT COUNT(*) FROM dbo.EmpleadoNegocio'
& $sqlcmd @options -d $db -i (Join-Path $repo 'database/008_empleados_negocio.sql')
if ($LASTEXITCODE -ne 0) { throw 'Falló la reaplicación de 008.' }
Check ((Sql 'SELECT COUNT(*) FROM dbo.EmpleadoNegocio') -eq $antesMigracion) 'Empleados: migración 008 reaplicable sin crear permisos ni perder filas.'
$equipoClientes=@()
$equipoPerfiles=@()
foreach($indice in 1..3) {
    $nuevoCliente=[Net.Http.HttpClient]::new()
    $nuevoCliente.BaseAddress=[Uri]$url
    $nuevoCliente.Timeout=[TimeSpan]::FromSeconds(20)
    $clients += $nuevoCliente
    $equipoClientes += $nuevoCliente
    $correoEquipo=[Guid]::NewGuid().ToString('N')+'@example.invalid'
    $sesionEquipo=Read (Send $nuevoCliente POST '/api/auth/registro' @{correo=$correoEquipo;contrasena='EmpleadoLocal123!';nombres='Empleado';apellidoPaterno="Prueba$indice";aceptaTerminos=$true;aceptaPrivacidad=$true}) 200
    $nuevoCliente.DefaultRequestHeaders.Authorization=[Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$sesionEquipo.accessToken)
    $equipoPerfiles += Read (Send $nuevoCliente GET '/api/cuenta') 200
}
$recepcion=$equipoClientes[0]; $despacho=$equipoClientes[1]; $sinPermiso=$equipoClientes[2]
$recId=$equipoPerfiles[0].cuentaId; $pedId=$equipoPerfiles[1].cuentaId; $sinId=$equipoPerfiles[2].cuentaId
$negEquipo=Read (Send $owner POST '/api/negocios' @{nombreComercial='Empresa con equipo';primeraSede=@{nombre='Equipo';distritoId='160101';linea='Calle equipo 123'}}) 201
$eid=$negEquipo.negocioId
$rutaEquipo="/api/negocios/$eid/empleados"
$null=Read (Send $recepcion GET $rutaEquipo) 403
$null=Read (Send $recepcion POST $rutaEquipo @{correo=$equipoPerfiles[0].correo;rol='ENCARGADO'}) 403
$null=Read (Send $owner POST $rutaEquipo @{correo=$equipoPerfiles[0].correo;rol='ADMINISTRADOR'}) 400
$null=Read (Send $owner POST $rutaEquipo @{correo='no-es-correo';rol='PEDIDOS'}) 400
$null=Read (Send $owner POST $rutaEquipo @{correo=$profiles[0].correo;rol='ENCARGADO'}) 400
$rec=Read (Send $owner POST $rutaEquipo @{correo=$equipoPerfiles[0].correo;rol='RECEPCIONISTA'}) 201
$ped=Read (Send $owner POST $rutaEquipo @{correo=$equipoPerfiles[1].correo;rol='PEDIDOS'}) 201
$null=Read (Send $owner POST $rutaEquipo @{correo=$equipoPerfiles[0].correo;rol='RECEPCIONISTA'}) 409
$miEquipo=@(Read (Send $recepcion GET '/api/cuenta/negocios-colaborador') 200)
Check ($miEquipo.Count -eq 1 -and $miEquipo[0].negocioId -eq $eid -and $miEquipo[0].gestionaAgenda -and !$miEquipo[0].gestionaPedidos -and !$equipoPerfiles[0].esPrestador) 'Empleados: cuenta cliente sin perfil prestador accede al negocio asignado con permisos explícitos; alta duplicada y roles inválidos rechazados.'
$null=Read (Send $recepcion GET "/api/negocios/$bid/reservas") 404
$null=Read (Send $recepcion GET "/api/negocios/$bid/agenda/horarios") 404
$null=Read (Send $recepcion GET "/api/negocios/$eid/reservas-productos") 404
$null=Read (Send $despacho GET "/api/negocios/$eid/agenda/horarios") 404
$null=Read (Send $despacho GET "/api/negocios/$eid/reservas") 404
$null=Read (Send $recepcion GET '/api/administracion/categorias') 403
$null=Read (Send $recepcion GET "/api/negocios/$eid/servicios") 403
$null=Read (Send $recepcion GET "/api/negocios/$eid/productos") 403
$null=Read (Send $recepcion POST "/api/pagos/$paymentId/reembolso" @{motivo='Sin permiso'}) 403
$null=Read (Send $recepcion POST "/api/pagos/$paymentId/comprobante" @{serie='B001';tipoDocumento='DNI';numeroDocumento='12345678';nombreReceptor='Sin permiso'}) 403
Check $true 'Empleados: aislamiento entre negocios, matriz por rol y denegación de administración, catálogo y cobros.'
$sedEquipo=@(Read (Send $owner GET "/api/negocios/$eid/sedes") 200)
$servEquipo=Read (Send $owner POST "/api/negocios/$eid/servicios" @{categoriaId=$category;nombre='Atención equipo';duracionMinutos=30;precio=20;admiteDomicilio=$false;activo=$true}) 201
$profEquipo=Read (Send $owner POST "/api/negocios/$eid/profesionales" @{cuentaId=$sinId;activo=$true}) 200
$null=Read (Send $owner PUT "/api/negocios/$eid/profesionales/$($profEquipo.profesionalId)/servicios/$($servEquipo.servicioId)") 204
$null=Read (Send $sinPermiso GET "/api/negocios/$eid/agenda/horarios") 403
$contextoEquipo=Read (Send $recepcion GET "/api/negocios/$eid/agenda/contexto") 200
$null=Read (Send $despacho GET "/api/negocios/$eid/agenda/contexto") 404
$fechaEquipo=[DateTime]::UtcNow.Date.AddDays(5)
$horasEquipo=@{profesionalId=$profEquipo.profesionalId;sedeId=$sedEquipo[0].sedeId;diaSemana=(([int]$fechaEquipo.DayOfWeek+6)%7)+1;horaInicio='09:00:00';horaFin='11:00:00';vigenciaDesde=$fechaEquipo.ToString('yyyy-MM-dd')}
$horEquipo=Read (Send $recepcion POST "/api/negocios/$eid/agenda/horarios" $horasEquipo) 200
$null=Read (Send $recepcion PUT "/api/negocios/$eid/agenda/horarios/$($horEquipo.horarioId)" $horasEquipo) 200
$null=Read (Send $recepcion POST "/api/negocios/$eid/agenda/horarios/$($horEquipo.horarioId)/turnos" @{servicioId=$servEquipo.servicioId;desde=$fechaEquipo.ToString('yyyy-MM-dd');hasta=$fechaEquipo.ToString('yyyy-MM-dd')}) 200
$turnosEquipo=@(Read (Send $buyer GET "/api/servicios/$($servEquipo.servicioId)/agenda") 200)
$null=Read (Send $recepcion PUT "/api/negocios/$eid/agenda/turnos/$($turnosEquipo[0].turnoId)/bloqueo" @{motivo='Bloqueo de recepción'}) 204
$null=Read (Send $recepcion PUT "/api/negocios/$eid/agenda/turnos/$($turnosEquipo[0].turnoId)/bloqueo" @{motivo=$null}) 204
Check ($contextoEquipo.sedes.Count -eq 1 -and $turnosEquipo.Count -eq 4) 'Empleados: recepción consulta contexto, crea/edita horario, genera y bloquea turnos; profesional vinculado no gana permisos.'
$resEquipo=Read (Send $buyer POST '/api/reservas' @{turnoId=$turnosEquipo[0].turnoId;servicioId=$servEquipo.servicioId}) 201
$null=Read (Send $despacho PUT "/api/reservas/$($resEquipo.reservaId)/estado" @{estado='CONFIRMADA';version=$resEquipo.version}) 404
$resEquipo=Read (Send $recepcion PUT "/api/reservas/$($resEquipo.reservaId)/estado" @{estado='CONFIRMADA';version=$resEquipo.version}) 200
$histEquipo=@(Read (Send $recepcion GET "/api/reservas/$($resEquipo.reservaId)/historial") 200)
$null=Read (Send $despacho GET "/api/reservas/$($resEquipo.reservaId)/historial") 404
$resEquipo=Read (Send $recepcion PUT "/api/reservas/$($resEquipo.reservaId)/estado" @{estado='CANCELADA';version=$resEquipo.version;motivo='Cambio gestionado por recepción'}) 200
Check ($histEquipo[-1].cuentaId -eq $recId -and (Sql "SELECT TOP(1) CuentaId FROM dbo.HistorialEstadoReserva WHERE ReservaId=$($resEquipo.reservaId) ORDER BY HistorialId DESC") -eq "$recId") 'Empleados: confirmación/cancelación e historial guardan la cuenta real del empleado.'
$prodEquipo=Read (Send $owner POST "/api/negocios/$eid/productos" @{categoriaId=$pcategory;nombre='Producto equipo';precio=12;controlaStock=$true;stockDisponible=5;activo=$true}) 200
$pedidoEquipo=Read (Send $buyer POST '/api/reservas-productos' @{negocioId=$eid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$prodEquipo.productoId;cantidad=1})}) 201
$null=Read (Send $recepcion GET "/api/reservas-productos/$($pedidoEquipo.reservaProductoId)") 404
$null=Read (Send $despacho GET "/api/reservas-productos/$($pedidoEquipo.reservaProductoId)") 200
$null=Read (Send $despacho GET "/api/negocios/$eid/reservas-productos") 200
$pedidoEquipo=Read (Send $despacho PUT "/api/reservas-productos/$($pedidoEquipo.reservaProductoId)/estado" @{estado='ENTREGADA';version=$pedidoEquipo.version}) 200
Check ((Sql "SELECT TOP(1) CuentaId FROM dbo.HistorialReservaProducto WHERE ReservaProductoId=$($pedidoEquipo.reservaProductoId) ORDER BY HistorialId DESC") -eq "$pedId") 'Empleados: Pedidos consulta detalle y registra entrega con su actor real.'
$null=Read (Send $owner PUT "$rutaEquipo/$recId" @{rol='ENCARGADO';activo=$true}) 200
$null=Read (Send $recepcion GET "/api/negocios/$eid/reservas-productos") 200
$null=Read (Send $recepcion GET "/api/negocios/$eid/reservas") 200
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 200
$null=Read (Send $owner PUT "$rutaEquipo/$recId" @{rol='PEDIDOS';activo=$true}) 200
$null=Read (Send $recepcion GET "/api/negocios/$eid/reservas") 404
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 404
$null=Read (Send $owner DELETE "$rutaEquipo/$recId") 204
$null=Read (Send $recepcion GET "/api/negocios/$eid/reservas-productos") 403
$null=Read (Send $recepcion GET "/api/reservas/$($resEquipo.reservaId)/historial") 404
$null=Read (Send $recepcion PUT "/api/reservas-productos/$($pedidoEquipo.reservaProductoId)/estado" @{estado='ENTREGADA';version=$pedidoEquipo.version}) 404
$misTrasRevocar=@(Read (Send $recepcion GET '/api/cuenta/negocios-colaborador') 200)
$eventosAntes=Sql "SELECT COUNT(*) FROM dbo.HistorialEmpleadoNegocio WHERE NegocioId=$eid"
$null=Read (Send $owner DELETE "$rutaEquipo/$recId") 204
Check ($misTrasRevocar.Count -eq 0 -and (Sql "SELECT COUNT(*) FROM dbo.HistorialEmpleadoNegocio WHERE NegocioId=$eid") -eq $eventosAntes) 'Empleados: cambio de rol y revocación efectivos con el mismo token; revocar dos veces no duplica auditoría.'
$null=Read (Send $owner PUT "$rutaEquipo/$recId" @{rol='RECEPCIONISTA';activo=$true}) 200
$null=Sql "UPDATE dbo.Cuenta SET Estado='SUSPENDIDA' WHERE CuentaId=$recId"
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 403
$null=Read (Send $owner PUT "$rutaEquipo/$recId" @{rol='ENCARGADO';activo=$true}) 400
$null=Sql "UPDATE dbo.Cuenta SET Estado='ACTIVA' WHERE CuentaId=$recId"
$null=Sql "UPDATE dbo.Cuenta SET Estado='SUSPENDIDA' WHERE CuentaId=$($profiles[0].cuentaId)"
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 403
$null=Sql "UPDATE dbo.Cuenta SET Estado='ACTIVA' WHERE CuentaId=$($profiles[0].cuentaId)"
$null=Sql "UPDATE dbo.Negocio SET Estado='SUSPENDIDO' WHERE NegocioId=$eid"
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 403
$null=Sql "UPDATE dbo.Negocio SET Estado='ACTIVO' WHERE NegocioId=$eid"
$null=Read (Send $recepcion GET "/api/negocios/$eid/agenda/horarios") 200
Check $true 'Empleados: suspensión de empleado/dueño o negocio inactivo invalida la delegación.'
# Tener perfil prestador propio no permite administrar el equipo de otra persona.
$null=Read (Send $recepcion POST '/api/cuenta/prestador' @{tipoPrestador='EMPRESA';ruc='20000000088';razonSocial='Otra empresa';aceptaCondicionesVendedor=$true;aceptaPublicacion=$true;aceptaPedidos=$true}) 201
$null=Read (Send $owner POST "/api/administracion/solicitudes-prestador/$recId/aprobar") 200
$null=Read (Send $recepcion GET $rutaEquipo) 404
$null=Read (Send $recepcion PUT "$rutaEquipo/$recId" @{rol='ENCARGADO';activo=$true}) 404
$null=Read (Send $recepcion DELETE "$rutaEquipo/$pedId") 404
$null=Read (Send $recepcion GET "$rutaEquipo/historial") 404
$histAccesos=@(Read (Send $owner GET "$rutaEquipo/historial") 200)
Check ($histAccesos.Count -eq 6 -and @($histAccesos | Where-Object actorId -ne $profiles[0].cuentaId).Count -eq 0) 'Empleados: solo el dueño administra accesos; auditoría de alta, cambios, revocación y reactivación registra al dueño.'

$conteoEquipo=Sql 'SELECT COUNT(*) FROM dbo.EmpleadoNegocio'
$conteoHistorial=Sql 'SELECT COUNT(*) FROM dbo.HistorialEmpleadoNegocio'
& $sqlcmd @options -d $db -i (Join-Path $repo 'database/008_empleados_negocio.sql')
if ($LASTEXITCODE -ne 0) { throw 'Falló reaplicar 008 con datos.' }
Check ((Sql 'SELECT COUNT(*) FROM dbo.EmpleadoNegocio') -eq $conteoEquipo -and (Sql 'SELECT COUNT(*) FROM dbo.HistorialEmpleadoNegocio') -eq $conteoHistorial) 'Empleados: reaplicar migración con datos conserva equipo y auditoría.'

$altasEquipo=EnviarPostsSimultaneos @($owner,$owner) @($rutaEquipo,$rutaEquipo) @(@{correo=$equipoPerfiles[2].correo;rol='PEDIDOS'},@{correo=$equipoPerfiles[2].correo;rol='PEDIDOS'})
$codigosEquipo=@($altasEquipo | ForEach-Object { [int]$_.StatusCode } | Sort-Object)
foreach($respuestaEquipo in $altasEquipo) { $null=Read $respuestaEquipo @(201,409) }
Check (($codigosEquipo -join ',') -eq '201,409' -and (Sql "SELECT COUNT(*) FROM dbo.EmpleadoNegocio WHERE NegocioId=$eid AND CuentaId=$sinId") -eq '1' -and (Sql "SELECT COUNT(*) FROM dbo.HistorialEmpleadoNegocio WHERE NegocioId=$eid AND EmpleadoId=$sinId") -eq '1') 'Empleados: altas simultáneas dejan una membresía y un evento, con 201/409.'
$pedidoCancelEquipo=Read (Send $buyer POST '/api/reservas-productos' @{negocioId=$eid;claveOperacion=[Guid]::NewGuid().ToString();productos=@(@{productoId=$prodEquipo.productoId;cantidad=2})}) 201
$pedidoCancelEquipo=Read (Send $despacho PUT "/api/reservas-productos/$($pedidoCancelEquipo.reservaProductoId)/estado" @{estado='CANCELADA';version=$pedidoCancelEquipo.version;motivo='Cancelación por empleado'}) 200
$null=Read (Send $despacho PUT "/api/reservas-productos/$($pedidoCancelEquipo.reservaProductoId)/estado" @{estado='CANCELADA';version=$pedidoCancelEquipo.version;motivo='Reintento'}) 200
Check ((Sql "SELECT StockDisponible FROM dbo.Producto WHERE ProductoId=$($prodEquipo.productoId)") -eq '4' -and (Sql "SELECT COUNT(*) FROM dbo.HistorialReservaProducto WHERE ReservaProductoId=$($pedidoCancelEquipo.reservaProductoId) AND Estado='CANCELADA' AND CuentaId=$pedId") -eq '1') 'Empleados: cancelar un pedido repone stock una sola vez y conserva al empleado como actor.'
