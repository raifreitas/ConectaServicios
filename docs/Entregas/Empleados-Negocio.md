# Empleados por negocio

El titular agrega por correo a una cuenta activa. Cada vínculo pertenece a un negocio y tiene su propio rol. La misma cuenta puede ser cliente, prestadora o colaboradora en distintos negocios.

| Rol | Agenda | Reservas | Pedidos |
| --- | --- | --- | --- |
| Recepcionista | Consulta y gestión | Consulta y cambios de estado | |
| Pedidos | | | Consulta, entrega y cancelación |
| Encargado | Consulta y gestión | Consulta y cambios de estado | Consulta, entrega y cancelación |

El titular gestiona el equipo. La delegación se consulta en cada petición y una revocación o un cambio de rol se aplica a peticiones nuevas con el mismo token. Una cuenta suspendida, un titular suspendido o un negocio inactivo impiden el acceso delegado. La emisión de comprobantes y los reembolsos siguen reservados al titular.

| Método y ruta | Función |
| --- | --- |
| `GET /api/negocios/{negocioId}/empleados` | Lista empleados activos e inactivos. |
| `POST /api/negocios/{negocioId}/empleados` | Vincula una cuenta por correo y rol. |
| `PUT /api/negocios/{negocioId}/empleados/{cuentaId}` | Cambia el rol o reactiva el vínculo. |
| `DELETE /api/negocios/{negocioId}/empleados/{cuentaId}` | Revoca el vínculo y conserva el historial. |
| `GET /api/negocios/{negocioId}/empleados/historial` | Consulta los últimos 200 cambios. |
| `GET /api/cuenta/negocios-colaborador` | Devuelve negocios y permisos de la sesión. |
| `GET /api/negocios/{negocioId}/agenda/contexto` | Devuelve sedes, profesionales, servicios y asignaciones para gestionar la agenda. |

La migración `008_empleados_negocio.sql` crea `EmpleadoNegocio` e `HistorialEmpleadoNegocio`. Los cambios de equipo guardan la cuenta del actor. Las operaciones críticas de Agenda, Reservas y Pedidos conservan sus transacciones de SQL directo y validan la delegación antes de escribir. `/health/ready` comprueba el esquema 008.

Las rutas de equipo pueden probarse desde Swagger o con [Empleados.http](../../src/ConectaServicios.Api/SolicitudesHttp/Empleados.http). La gestión de equipo en MAUI queda pendiente del panel del prestador.

```powershell
.\scripts\Probar-CicloCompleto.ps1 -Empleados
```
