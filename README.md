# ConectaServicios

La base de trabajo local se llama `ConectaServicios_Demo`. La revisión de requisitos y normalización está en [docs/Revisiones/Revision-base-datos.md](docs/Revisiones/Revision-base-datos.md).

Aplicación de reservas para Iquitos. El cliente de escritorio en .NET MAUI consulta una API ASP.NET Core. Puede buscar servicios, ver precios en soles y turnos libres/ocupados en hora de Perú, crear su cuenta, solicitar un turno y consultar el estado en **Mis reservas**. La API conserva el precio acordado y registra las operaciones en UTC.

Los diez sprints de la API están implementados con pagos y comprobantes simulados. Consulta la [guía de demostración y pruebas](docs/Entregas/Sprints-04-10-Entrega.md). MAUI muestra turnos libres y ocupados; los módulos nuevos de administración y cobro se prueban en Swagger.

## Organización del proyecto

La API agrupa sus módulos funcionales en [`src/ConectaServicios.Api/Modulos/`](src/ConectaServicios.Api/Modulos). Los archivos `*Endpoints.cs` registran las rutas y sus permisos. Los `*Dtos.cs` definen los datos de entrada y salida, y los `*Servicio.cs` contienen las reglas y el acceso a datos. `Validaciones/` reúne reglas de entrada de varios módulos. Salud se encuentra en `Modulos/Sistema/`.

[`Datos/Entidades/`](src/ConectaServicios.Api/Datos/Entidades) reúne las 31 entidades de EF Core y [`Datos/ReservasDb.cs`](src/ConectaServicios.Api/Datos/ReservasDb.cs) contiene sus mapeos a SQL Server. Las operaciones críticas de reservas, stock, pagos y numeración de comprobantes conservan SQL directo dentro de sus transacciones. `Seguridad/` y `Compartido/` contienen código que usan varios módulos. `Program.cs` registra los módulos y sus dependencias.

El cliente MAUI vive en [`src/ConectaServicios.App/`](src/ConectaServicios.App).

## Compilar en Windows

Desde la carpeta que contiene `ConectaServicios.slnx`, usa PowerShell con el SDK .NET 10 y la carga de trabajo MAUI para Windows. Para ejecutar la demo también necesitas una instancia local de SQL Server y la herramienta `sqlcmd` en el PATH. La conexión de desarrollo usa tu cuenta de Windows.

```powershell
dotnet build .\ConectaServicios.slnx
```

Si trabajas en otra máquina y falta la carga de MAUI, instálala con `dotnet workload install maui-windows`. También puedes abrir la solución en Visual Studio con soporte de .NET 10 y MAUI. [Instalación oficial](https://learn.microsoft.com/es-es/dotnet/maui/get-started/installation?view=net-maui-10.0)

## Ejecutar la demo

- Elige tu instancia de SQL Server, `localhost` o `.\SQLEXPRESS`. Si preparas la base, ejecuta `.\scripts\Preparar-Demo.ps1 -Servidor '<instancia>'`.
- Desde la raíz, ejecuta `dotnet user-secrets set "ConnectionStrings:ConectaServicios" 'Server=<instancia>;Database=ConectaServicios_Demo;Integrated Security=True;TrustServerCertificate=True' --project .\src\ConectaServicios.Api`, sustituyendo `<instancia>`.
- La configuración se guarda en tu perfil de Windows y se carga en Development con F5 y con `dotnet run --project .\src\ConectaServicios.Api --launch-profile http`.

Al ejecutar la API desde Visual Studio con F5 o Ctrl+F5 se abre Swagger UI automáticamente. El perfil HTTP abre http://localhost:5143/swagger y el perfil HTTPS abre https://localhost:7143/swagger. La interfaz está habilitada en el entorno Development y utiliza el documento OpenAPI de la API.

Para probar una ruta, despliega la operación, pulsa **Try it out**, completa los datos y pulsa **Execute**. Para rutas protegidas, ejecuta primero **POST /api/auth/login**, copia el campo **accessToken** y pégalo en **Authorize**, sin comillas ni el prefijo Bearer. Swagger añade ese prefijo al enviar la petición. Si necesitas una cuenta nueva, utiliza **POST /api/auth/registro**.

Swagger muestra 83 operaciones, incluidas siete de [empleados por negocio](docs/Entregas/Empleados-Negocio.md). Los permisos siguen aplicándose a cada petición, por lo que una cuenta de cliente recibe 403 al intentar administrar categorías o administradores. La apertura automática está configurada en los perfiles de Visual Studio de Properties/launchSettings.json. Si inicias con dotnet run, abre la URL de Swagger en tu navegador.

La integración utiliza Swashbuckle.AspNetCore.SwaggerUI sobre el documento ya generado por ASP.NET Core. [Referencia de Microsoft](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/using-openapi-documents).

En Visual Studio puedes seleccionar el perfil **ConectaServicios completo** en el desplegable junto a Iniciar y pulsar F5. El archivo compartido `ConectaServicios.slnLaunch` inicia la API con el perfil HTTP y el cliente MAUI para Windows. Si acabas de incorporar este archivo, vuelve a abrir la solución para que aparezca el perfil. La base de demostración debe estar preparada previamente.

Después de preparar tu base de demostración, deja la API en ejecución.

```powershell
dotnet run --project .\src\ConectaServicios.Api --launch-profile http --no-build
```

En una segunda terminal, desde la misma carpeta, abre la aplicación.

```powershell
dotnet run --project .\src\ConectaServicios.App --framework net10.0-windows10.0.19041.0
```

En la bienvenida puedes ingresar, crear una cuenta o elegir **Explorar catálogo** sin sesión. Selecciona un servicio y un turno. Después de reservar, abre **Mis reservas** para consultar el estado inicial `PENDIENTE`. La actualización de disponibilidad permite ver qué turnos siguen libres.

El script identifica la base de demo que él mismo crea, admite nuevas ejecuciones y repone turnos para fechas futuras. Si eliges otro nombre de base, usa `-Nombre` y pon el mismo valor en `Database` en tu configuración local. Para apuntar el cliente Windows a otra URL de la API, define `CONECTASERVICIOS_API_URL` antes de iniciarlo. Usa HTTPS al salir del equipo local.

## Actualizar una base existente

La 009 agrega la modalidad de entrega de pedidos y la 010 crea la tabla que usan las rutas de imágenes. Para actualizar una base existente, ejecuta `scripts/Actualizar-Base.ps1 -Servidor '<instancia>'`. El script verifica un respaldo antes de actualizar hasta 010. `scripts/Preparar-Demo.ps1` parte de 001 cuando la base está vacía, prepara el esquema hasta 009 y carga 003; ejecuta el actualizador si vas a usar imágenes. 011 agrega datos de demostración y 012 requiere el seed 006 para completar las coordenadas.

La migración permite varias sedes y reintentos de pago, admite los identificadores opcionales de prestadores y profesionales y protege los intervalos de trabajo de cada profesional. Comprueba compatibilidad y duración del servicio, domicilio y propietario de la dirección. Registra los cambios de estado junto con la reserva y exige pago aprobado al emitir el comprobante. Añade `StockDisponible` y `AsignadoPorCuentaId`. Los datos históricos desconocidos conservan valor nulo.

Guía para cambiar colores, formas y pantallas desde Visual Studio en [Editar la interfaz MAUI](docs/Guias/Editar-interfaz-MAUI.md).

## Prueba de dos reservas simultáneas

```powershell
.\scripts\Probar-Reservas.ps1
```

La prueba crea una base temporal de nombre único, levanta una API en un puerto local libre y registra dos clientes ficticios. Ambos solicitan el mismo turno. Comprueba que exactamente una petición reciba HTTP 201 y la otra HTTP 409, que el turno desaparezca de disponibilidad y que solo su titular pueda consultar la reserva. Al terminar cierra la API de prueba y elimina su base temporal.

## Prueba de direcciones, negocios y sedes

```powershell
.\scripts\Probar-Direcciones-Negocios.ps1
```

La prueba usa una base temporal para comprobar la consulta de ubigeos, la propiedad de direcciones y negocios, la creación atómica de la primera sede y la regla de sede activa mínima. Para ejecutar solicitudes manuales desde Visual Studio, usa [DireccionesNegocios.http](src/ConectaServicios.Api/SolicitudesHttp/DireccionesNegocios.http).

Las bases de prueba nuevas usan el nivel de compatibilidad 160 de SQL Server 2022. Para comprobar directamente las reglas del modelo en la demo, puedes ejecutar las pruebas SQL, que revierten sus datos al terminar.

```powershell
sqlcmd -S 'localhost' -E -C -b -I -f 65001 -d ConectaServicios_Demo -i '.\database\pruebas_integridad.sql'
```

## Contrato de la API

El sprint 1 añade gestión del perfil propio, alta de prestadores y administración autorizada. Su contrato, pruebas y demostración desde Visual Studio están en [Sprint 1 — Cuentas y permisos](docs/Entregas/Sprint-01-Cuentas.md). El avance general está en [Sprints de la API](docs/Sprints-API.md).

En desarrollo puedes consultar el [documento OpenAPI local](http://localhost:5143/openapi/v1.json).

| Método y ruta | Operación |
| --- | --- |
| `POST /api/auth/registro` | Crea la cuenta y el perfil de cliente y entrega un token de sesión. |
| `POST /api/auth/login` | Inicia sesión. |
| `GET /api/cuenta` | Consulta datos y perfiles propios. |
| `PUT /api/cuenta` | Edita los datos propios. |
| `POST /api/cuenta/cliente` | Habilita el perfil cliente de una cuenta activa. |
| `POST /api/cuenta/prestador` | Crea el perfil de prestador. |
| `GET /api/cuenta/prestador` | Consulta el perfil de prestador propio. |
| `PUT /api/cuenta/prestador` | Edita el perfil de prestador propio. |
| `GET /api/administracion/administradores` | Lista administradores con autorización administrativa. |
| `POST /api/administracion/administradores` | Asigna un administrador desde otra cuenta administradora. |
| `GET /api/categorias` | Lista las categorías disponibles y su ámbito. |
| `GET /api/servicios?buscar=consulta&categoriaId=1&negocioId=1&precioMin=10&precioMax=100&pagina=1&tamanoPagina=20` | Busca servicios presenciales de Iquitos; devuelve `items`, `total`, `pagina` y `tamanoPagina`. Los filtros son opcionales. |
| `GET /api/servicios/{id}` | Consulta el detalle público de un servicio activo. |
| `GET /api/servicios/{id}/turnos` | Lista turnos disponibles con profesional, sede e inicio y fin UTC. |
| `GET /api/administracion/categorias` | Lista categorías; requiere rol administrador. |
| `POST /api/administracion/categorias` | Crea una categoría con ámbito `SERVICIO`, `PRODUCTO` o `AMBOS`; requiere rol administrador. |
| `PUT /api/administracion/categorias/{id}` | Edita una categoría sin invalidar referencias existentes; requiere rol administrador. |
| `DELETE /api/administracion/categorias/{id}` | Elimina una categoría no utilizada; requiere rol administrador. |
| `GET /api/negocios/{negocioId}/servicios` | Lista los servicios del negocio propietario; requiere rol prestador. |
| `POST /api/negocios/{negocioId}/servicios` | Crea un servicio bajo el negocio propio; requiere rol prestador. |
| `PUT /api/negocios/{negocioId}/servicios/{servicioId}` | Edita, publica o desactiva un servicio propio; requiere rol prestador. |
| `POST /api/reservas` | Recibe `servicioId` y `turnoId` del cliente autenticado. |
| `GET /api/reservas` | Lista las reservas del titular de la sesión. |
| `GET /api/reservas/{id}` | Consulta una reserva del titular. |

MAUI cubre atención en local, agenda libre/ocupada y consultas del cliente. La API implementa administración de agenda, domicilio, valoraciones, productos con stock, pagos y comprobantes simulados; estas funciones se prueban desde Swagger. Las pasarelas y la emisión tributaria reales no forman parte de la simulación autorizada.

Para verificar la administración de servicios y categorías en una base temporal, ejecuta `.\scripts\Probar-Servicios.ps1`. Usa por defecto la instancia localhost. El script compila la API, crea y elimina una base efímera y comprueba permisos, validaciones y catálogo paginado. Incluye dos pruebas de protección de reservas domiciliarias y dos de precios fuera de rango, para un total de 18 grupos.

Los sprints 1, 2 y 3 están integrados. La protección del domicilio considera comprometidas las reservas cuyo estado tiene EsFinal=0. Los servicios admiten precios de 0.01 a 99999999.99 y los filtros de 0 a 99999999.99, con hasta dos decimales. El seguimiento y la evidencia se encuentran en docs/Sprints-API.md.


