# Entrega de los sprints 4 a 10

25 de noviembre de 2026. Alcance: API de ConectaServicios con pagos y comprobantes simulados por elección del propietario. No se incorporaron vencimientos a los 30 minutos, políticas porcentuales de cancelación/reembolso ni turnos con inicios cada 15 minutos propuestos por el compañero.

## Resultado por sprint

`scripts/Probar-CicloCompleto.ps1` ejecuta dos grupos por sprint en una base temporal de nombre único. Crea cuentas, negocio, servicios, profesionales, horarios, reservas y productos mediante HTTP. Inicializa un administrador local únicamente para preparar la categoría de productos. Para verificar una atención pasada simula el paso de una semana en un turno de esa base temporal, dentro de una transacción. No cambia fechas en la base principal. Al terminar cierra su API y elimina la base temporal.

| Sprint | Primera prueba | Segunda prueba | Resultado |
| --- | --- | --- | --- |
| 4, agenda | Profesionales con/sin cuenta, horario fijo, seis intervalos de 30 minutos y generación sin duplicados. | Rechazo de solapamientos/asociaciones inválidas, permisos y bloqueo de turnos. | Ambas correctas. |
| 5, reservas | Domicilio, aceptación del turno elegido, versión, actor/motivo y nueva reserva tras cancelación. | Rechazo libera el turno; clientes concurrentes reciben 201/409; domicilio ajeno rechazado. | Ambas correctas. |
| 6, valoraciones | Rechaza valoración prematura o de otro cliente. | Valoración de reserva atendida, duplicado rechazado y promedio correcto. | Ambas correctas. |
| 7, productos | Última unidad solicitada simultáneamente: una reserva y un conflicto, sin stock negativo. | Cancelación devuelve una vez, pedido inválido revierte todo y reintento no duplica. | Ambas correctas. |
| 8, pagos | Precio histórico, privacidad y eventos repetidos sin duplicar aprobación. | Intento rechazado, nueva aprobación y reembolso total explícito sin duplicación. | Ambas correctas. |
| 9, comprobantes | Emisión simultánea/repetida con un documento, aviso de simulación y consulta privada. | Numeración creciente; factura sin RUC rechazada. | Ambas correctas. |
| 10, entrega | Salud, esquema 005, Swagger, 76 operaciones, permisos y JSON inválido como 400. | Recorrido completo, integridad, entrega de producto, comprobante conservado tras reembolso y simulación deshabilitable. | Ambas correctas. |

También pasaron las regresiones: cuentas, 17 grupos; direcciones/negocios, 11; servicios, 18; y reserva simultánea/privacidad del recorrido inicial. API y MAUI compilaron con cero errores y cero advertencias. Una muestra de 20 consultas de agenda promedió 4,9 ms en este equipo; no constituye una prueba de carga de producción.

Evidencias locales: `artifacts/prueba-ciclo-completo.log`, `artifacts/ciclo-api.log`, `artifacts/regresion-*-final.log`, `artifacts/compilacion-final.log` y `artifacts/actualizacion-base-005.log`. Esa carpeta se excluye de Git; esta guía conserva el resumen y los scripts permiten reproducirlo.

## Organización del código

Los módulos nuevos están en `src/ConectaServicios.Api` y se registran desde `Program.cs`.

| Archivo | Responsabilidad |
| --- | --- |
| `Modulos/Agenda/Profesionales.cs` | Perfil, vínculo opcional con Cuenta y asignación de servicios. |
| `Modulos/Agenda/Agenda.cs` | Horario, vigencia, generación por duración, bloqueo y ocupación pública. |
| `Modulos/Reservas/Reservas.cs` | Solicitud, domicilio, consultas privadas, estados, versión e historial. |
| `Modulos/Reservas/Valoraciones.cs` | Calificación única tras atención y consulta agregada. |
| `Modulos/Productos/Productos.cs` | Catálogo, inventario global, pedidos con detalle y estados. |
| `Modulos/Cobros/Pagos.cs` | Intentos simulados, eventos idempotentes, consultas y reembolso. |
| `Modulos/Cobros/Comprobantes.cs` | Documento simulado, datos del emisor/receptor, numeración y reintentos. |
| `Modulos/Sistema/Salud.cs` | `/health/live` y `/health/ready`; el segundo verifica SQL y migración 005. |
| `Compartido/ErroresSql.cs` | Convierte conflictos SQL conocidos y errores de entrada en respuestas controladas. |

Se conserva la arquitectura de módulos de endpoints de los sprints anteriores. Los DTO definen entradas/salidas, los permisos se comprueban por petición y los cambios relacionados se guardan en transacciones mediante EF Core y SQL parametrizado.

## Reglas aplicadas

- El cliente elige un turno publicado. PENDIENTE ocupa ese turno; solo la cuenta del prestador dueño puede confirmarlo o rechazarlo. Confirmar conserva turno y profesional.
- Titular o dueño pueden cancelar una reserva pendiente o confirmada indicando motivo. Rechazo/cancelación liberan disponibilidad y conservan el historial. No hay vencimiento automático ni porcentajes configurables.
- `Version` contiene ocho bytes representados como base64 en JSON. Debe copiarse de la consulta más reciente al cambiar estado. Una versión antigua produce 409.
- El dueño puede marcar atención después del inicio programado; luego el titular puede valorar. Los estados finales no se reabren.
- Horarios: lunes 1 a domingo 7, hora local de Perú. Turnos guardados en UTC, con duración exacta del servicio. Se generan hasta 32 días por petición, omitiendo solapamientos existentes. Para servicios de duraciones distintas, el prestador publica intervalos compatibles; el generador no reemplaza turnos ni reservas previos.
- Cada pedido de productos pertenece a un negocio. Se acepta automáticamente y descuenta existencias atómicamente. Guarda cantidad, precio acordado y si descontó stock. Cancelar devuelve esas unidades una vez. ENTREGADA es final. No incluye inventario por sede ni logística de reparto.
- La devolución única de stock ya figuraba en el criterio original del sprint 7. No implica adoptar las políticas adicionales del compañero.
- Cada pago tiene exactamente uno de `reservaId` o `reservaProductoId`; el servidor calcula el monto. El servicio debe estar confirmado/atendido; el producto reservado/entregado. Una clave de operación identifica un intento. Otro origen/método con la misma clave produce conflicto. Tras rechazo se crea un intento con clave nueva.
- `eventoId` evita duplicar efectos de aprobación/rechazo. El reembolso simulado es completo, explícito y exclusivo del prestador. Cancelar no reembolsa automáticamente dinero.
- El comprobante conserva emisor/receptor históricos, serie y correlativo únicos. Solo el dueño emite para pago simulado aprobado; titular y dueño consultan. Se conserva tras reembolso. Muestra **SIMULACIÓN LOCAL — SIN VALIDEZ TRIBUTARIA**; no se transmite a SUNAT.

## Demostración desde Visual Studio

1. Abre `ConectaServicios.slnx`, selecciona la API y perfil `http`, compila y pulsa F5. Swagger abre en `http://localhost:5143/swagger`. El perfil **ConectaServicios completo** inicia también MAUI.
2. Ejecuta `GET /health/ready`: debe responder 200 con `esquema: "005"`. La base principal de este equipo ya está actualizada.
3. Registra dos cuentas con `/api/auth/registro`, una para prestador y otra para cliente. Alterna sus tokens con **Authorize**. El registro no concede privilegios administrativos.
4. Con el prestador, crea su perfil mediante `/api/cuenta/prestador`, un negocio con primera sede y un servicio con categoría compatible consultada en `/api/categorias`.
5. Crea un profesional con nombres o `cuentaId`, asígnale el servicio mediante `PUT /api/negocios/{negocioId}/profesionales/{id}/servicios/{servicioId}`, registra horario y publica turnos desde `POST /api/negocios/{negocioId}/agenda/horarios/{id}/turnos`.
6. Con el cliente, consulta `/api/servicios/{id}/agenda` y solicita un turno LIBRE por `/api/reservas`. Con el prestador, consulta `/api/negocios/{negocioId}/reservas`, copia `version` y confirma mediante `PUT /api/reservas/{id}/estado`. Para demostrar liberación, cancela con motivo y solicita ese turno desde otra cuenta.
7. Con el titular de una reserva confirmada, crea `/api/pagos` con una clave GUID nueva. Envía a `/api/pagos/{id}/simular` otro GUID como `eventoId` y `resultado: "APROBADO"` o `"RECHAZADO"`. Repite el mismo evento: no se duplica. YAPE, PLIN, TARJETA y TRANSFERENCIA son opciones simuladas.
8. Con el prestador, emite `/api/pagos/{id}/comprobante`, por ejemplo serie B001, tipo DNI, número de ocho dígitos y nombre del receptor. Su perfil necesita un RUC con formato válido. Para F001, el receptor debe tener tipo RUC.
9. Para productos, publica un producto con categoría PRODUCTO/AMBOS, precio y stock; solicítalo por `/api/reservas-productos` con el cliente. No necesita aprobación. Comprueba stock, cancelación, entrega y pago usando `reservaProductoId`.
10. Las valoraciones requieren una atención registrada cuyo inicio haya pasado. No cambies fechas reales para adelantar esta prueba: el script automatizado prepara ese escenario en su base temporal.

La creación de categorías requiere Administrador, conforme al sprint 1. Si no existe uno, `scripts/Iniciar-Administrador.ps1` inicializa el primero con una cuenta elegida explícitamente. No se asignaron administradores nuevos en la base principal para esta entrega.

### Navegación en vivo en MAUI

Al abrir la app, pulsa **Explorar catálogo** en la bienvenida para iniciar el recorrido público. Después usa las pestañas y los botones de navegación de cada pantalla para pasar entre el catálogo, el detalle y tus reservas o pedidos.

Durante la exposición, evita usar **Atrás** del sistema desde el catálogo para volver a la bienvenida y entrar de nuevo. Al reingresar se crea una instancia nueva de `HomePage`, el catálogo vuelve a **Servicios** y se reinician los filtros y la paginación.

Ejemplo de cambio de estado (sustituir versión):

```json
{ "estado": "CANCELADA", "version": "VERSION_BASE64_RECIBIDA", "motivo": "Cambio de planes" }
```

Ejemplo de pedido (sustituir identificadores y usar un GUID nuevo por pedido):

```json
{
  "negocioId": 1,
  "claveOperacion": "64871940-b1c9-4c60-a6d4-39694844305f",
  "productos": [{ "productoId": 1, "cantidad": 2 }]
}
```

## Base de datos, ejecución y límites

La migración `005_ciclo_completo.sql` es transaccional y repetible. Conserva datos, añade RECHAZADA y cambia la unicidad absoluta de Turno por unicidad de ocupación para PENDIENTE/CONFIRMADA/ATENDIDA. Añade `ReservaProducto`, `DetalleReservaProducto`, `HistorialReservaProducto`, `EventoPago` y `Reembolso`: de 24 a 29 tablas.

Cabecera y detalle de productos separan dependencias; el total se calcula desde el detalle. Precio acordado y stock descontado son hechos de cada operación. Se conserva la normalización previa de profesional/cuenta, domicilio y tipo de comprobante derivado de serie. Pago referencia exactamente una clase de reserva mediante claves foráneas y CHECK.

`ConectaServicios_Demo` ya recibió 005. Antes se creó y verificó un respaldo COPY_ONLY con CHECKSUM:

`C:\Program Files\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQL\Backup\ConectaServicios_Demo_pre005_20261125_174815.bak`

Después, DBCC CHECKDB no informó errores; las restricciones están habilitadas y confiables, sin turnos solapados ni fuera de horario. Para otra copia con 004, `scripts/Actualizar-Base.ps1` respalda y verifica antes de aplicar 005. Para una base nueva, `Preparar-Demo.ps1` instala todo. Una segunda aplicación de 005 no vuelve a crear estructuras.

Prueba reproducible de los sprints nuevos:

```powershell
.\scripts\Probar-CicloCompleto.ps1
```

Configuración: `ConnectionStrings__ConectaServicios` indica SQL Server. `ASPNETCORE_ENVIRONMENT=Development` habilita Swagger. `Simulacion:Habilitada=true` está en `appsettings.Development.json`; se apaga con `Simulacion__Habilitada=false`. Las escrituras simuladas se rechazan fuera de Development incluso con esa opción activada.

`dotnet publish .\src\ConectaServicios.Api -c Release` genera el servidor. Un despliegue necesita conexión configurada, identidad SQL con permisos limitados, HTTPS y persistencia de claves de protección de datos. Los proveedores reales, validación tributaria oficial y pruebas de carga requieren otra entrega; los sprints 8 y 9 se cierran con la simulación autorizada.

MAUI conserva las pantallas de cliente y añade turnos ocupados visibles y solicitud solo de libres. La administración, productos, pagos y comprobantes se demuestran en Swagger: no se crearon todas esas pantallas en MAUI.


