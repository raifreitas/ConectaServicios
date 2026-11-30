# Sprint 1 — Cuentas y permisos

Sprint completado. La API permite consultar y editar la cuenta propia, habilitar y editar el perfil prestador, activar el perfil cliente de cuentas existentes y asignar administradores desde una cuenta administradora autorizada.

## Contrato

| Método | Ruta | Permiso | Resultado |
| --- | --- | --- | --- |
| POST | /api/auth/registro | Público | 200 con sesión. Crea Cuenta y Cliente juntos. |
| POST | /api/auth/login | Público | 200 con sesión para una cuenta activa, incluidos prestadores y administradores sin perfil cliente. |
| GET | /api/cuenta | Cuenta activa | Datos propios y EsCliente, EsPrestador y EsAdministrador. |
| PUT | /api/cuenta | Cuenta activa | Reemplaza correo, nombres, apellidos y teléfono propios. Devuelve el perfil. |
| POST | /api/cuenta/cliente | Cuenta activa | 201 al habilitar Cliente. 409 si ya existe. |
| POST | /api/cuenta/prestador | Cuenta activa | 201 al crear el perfil prestador. |
| GET | /api/cuenta/prestador | Prestador activo | Datos del prestador autenticado. |
| PUT | /api/cuenta/prestador | Prestador activo | Reemplaza los datos propios del prestador. |
| GET | /api/administracion/administradores?pagina=1 | Administrador activo | Lista administrativa paginada, 50 filas por página. |
| POST | /api/administracion/administradores | Administrador activo | Recibe cuentaId, asigna el perfil a una cuenta activa y registra al asignador. Devuelve 201. |

Las rutas privadas responden 401 cuando falta una sesión válida y 403 cuando la cuenta carece del permiso o está suspendida. Las entradas inválidas reciben 400. Correo, documento, RUC o perfiles duplicados reciben 409. Asignar administración a una cuenta inexistente o inactiva devuelve 404.

El PUT de cuenta requiere correo, nombres y apellido paterno. Apellido materno y teléfono admiten null. El correo se normaliza a minúsculas. Los límites de longitud siguen el esquema SQL. Los datos de contraseña, estado, identificador y privilegios quedan fuera del contrato editable.

El prestador INDEPENDIENTE requiere tipo y número de documento. DNI debe tener ocho dígitos. CE y PASAPORTE admiten números de documento de hasta doce caracteres. EMPRESA requiere RUC de once dígitos y razón social de hasta 150 caracteres. La validación de RUC comprueba el formato definido en el esquema y su unicidad, sin efectuar una consulta externa de identidad.

## Organización del código

- Modulos/Cuentas/Cuentas.cs reúne los contratos y rutas del perfil propio.
- Modulos/Cuentas/Prestadores.cs contiene alta, consulta, edición y validaciones del prestador.
- Modulos/Cuentas/Administradores.cs implementa listado y asignación interna.
- Seguridad/Permisos.cs registra políticas para CuentaActiva, Cliente, Prestador y Administrador. El manejador consulta el estado y los perfiles vigentes en SQL Server.
- Compartido/DatosPerfil.cs comparte las validaciones de cuenta entre registro y edición.
- Modulos/Cuentas/Autenticacion.cs inicia sesión consultando Cuenta. Conserva el formato de sesión que consume MAUI.
- Datos/ReservasDb.cs incorpora el teléfono al mapeo de Cuenta.
- Modulos/Reservas/Reservas.cs aplica la política Cliente y obtiene siempre la identidad del token.
- Program.cs registra los módulos y documenta la seguridad de las operaciones con OpenAPI.

Las rutas de perfil usan la identidad autenticada. Enviar cuentaId o roles adicionales en el JSON del perfil no cambia al destinatario ni concede permisos. Los perfiles se consultan al autorizar cada petición, de modo que una suspensión o retirada de privilegios se aplica también a tokens emitidos previamente.

La implementación utiliza las tablas existentes y sus índices únicos. Este sprint se instala recompilando la API sobre la base que ya tiene las migraciones 002 y 004.

## Primer administrador

El responsable de SQL Server inicializa el primer administrador para una cuenta existente y activa, identificada explícitamente por CuentaId.

Desde PowerShell, en la raíz del proyecto, sustituye 123 por la cuenta seleccionada.

```powershell
.\scripts\Iniciar-Administrador.ps1 -CuentaId 123
```

El script usa autenticación de Windows, una transacción y un bloqueo de inicialización. Se detiene si ya existe un administrador. Para el primero registra la misma cuenta como asignadora, identificando esta inicialización local. Las siguientes asignaciones se realizan con POST /api/administracion/administradores y un token de administrador. Este mecanismo se probó en una base temporal. La selección del primer administrador de la base principal corresponde al propietario del proyecto.

## Prueba con clics en Visual Studio

1. Selecciona el perfil ConectaServicios completo e inicia con F5.
2. Abre src → ConectaServicios.Api → SolicitudesHttp → Cuentas.http.
3. Ajusta el correo ficticio al inicio del archivo y pulsa Enviar solicitud sobre la petición de registro.
4. Copia accessToken de la respuesta en la variable token del archivo. Para una cuenta ya registrada, usa la petición de login.
5. Envía GET /api/cuenta. Debes ver esCliente en true y esPrestador en false.
6. Envía PUT /api/cuenta y comprueba el nombre modificado.
7. Envía POST /api/cuenta/prestador. Con el documento ficticio disponible obtendrás 201. Si ya fue utilizado, cambia el documento para esta cuenta.
8. Repite GET /api/cuenta. Debes ver esCliente y esPrestador en true.
9. Envía la consulta administrativa. Para esta cuenta se espera 403.
10. Envía la última petición sin token. Se espera 401.

Estas solicitudes manuales crean datos ficticios en la base configurada para la API. Para una prueba aislada utiliza el script automatizado.

## Evidencia automatizada

```powershell
.\scripts\Probar-Cuentas.ps1
.\scripts\Probar-Reservas.ps1
```

Ambos scripts crean una base temporal con nombre único, inician una API local y eliminan esa base al finalizar.

La prueba de cuentas terminó con 17 grupos satisfactorios. Cubrió registro, privacidad del hash, edición del titular, validaciones, duplicados, cambio de correo, alta y edición de independiente y empresa, coexistencia de perfiles, cuentas sin Cliente, administración autorizada y auditada, revocación y suspensión con tokens anteriores, concurrencia de documentos y descripción de seguridad en OpenAPI.

La prueba de reservas terminó correctamente. Dos clientes solicitaron el mismo turno y recibieron 201 y 409. Se verificaron catálogo, login, reserva privada y retirada del turno ocupado de la disponibilidad.

La solución completa, API y MAUI para Windows, compiló con cero errores y cero advertencias. Una ejecución inicial del compilador terminó sin diagnóstico. La repetición con servidores de compilación deshabilitados y un solo nodo completó ambos proyectos correctamente.

## Alcance entregado

Las nuevas operaciones están disponibles en la API y en el archivo de prueba HTTP. Las pantallas MAUI para administrar estos perfiles corresponden al trabajo de interfaz que se programe posteriormente. Las reservas mantienen el comportamiento anterior hasta el sprint 5, donde se implementarán aceptación, rechazo y liberación de turnos.

Referencia de implementación de las políticas y su registro con dependencias de Entity Framework. [Documentación de Microsoft](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/dependencyinjection).


