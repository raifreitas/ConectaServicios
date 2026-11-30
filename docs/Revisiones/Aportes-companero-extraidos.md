# Aportes extraídos antes de limpiar la copia del compañero

25 de noviembre de 2026. El propietario confirmó la eliminación de `artifacts/revision-companero/` y se eliminó por completo: 977 archivos, 348035695 bytes (331,91 MiB de contenido). Se conservaron los 16 archivos de `artifacts/aportes-companero/` y este resumen, comprobando sus hashes antes y después.

Se comparó la copia con el proyecto principal reorganizado y, para identificar los cambios anteriores a la integración, con `artifacts/respaldo-integracion-cd182bf9016a47188a6233c6d0804212/`. La evaluación inicial está en [Revision-entrega-companero.md](Revision-entrega-companero.md).

## Aportes y situación actual

| Aporte | Archivos de origen | Situación en el proyecto principal |
| --- | --- | --- |
| Direcciones y ubigeos; dirección predeterminada del cliente | Direcciones.cs | Integrado; contenido idéntico al de la copia. |
| Negocios y sedes, propiedad, sede principal y protección de la última activa | Negocios.cs | Integrado; el principal permite reutilizar internamente dos auxiliares de permisos/bloqueo para los módulos posteriores. |
| Categorías, ámbitos y referencias | Categorias.cs | Integrado; idéntico. |
| Publicación y edición de servicios | Servicios.cs | Integrado; la copia contiene también las correcciones posteriores de precios y domicilio. |
| Catálogo con detalle, filtros y paginación | Catalogo.cs | Integrado; el principal añade la liberación de turnos cancelados/rechazados. |
| Consumo del catálogo paginado y botones Anterior/Siguiente | ApiClient.cs y HomePage.cs | Integrado. HomePage es idéntico; ApiClient ahora consulta agenda con estados de ocupación. |
| Ejemplos HTTP del sprint 2 | DireccionesNegocios.http | Integrado e idéntico, en SolicitudesHttp. |
| Pruebas de sprints 2 y 3 y adaptación de reservas | Probar-Direcciones-Negocios.ps1, Probar-Servicios.ps1 y Probar-Reservas.ps1 | Integradas e idénticas a esta copia revisada. |
| Registro de módulos, solución, documentación y plan | Program.cs, ConectaServicios.slnx, README.md y Sprints-API.md | Sustituidos por las versiones vigentes con los diez sprints y las decisiones del propietario. |

No se identificó una funcionalidad pendiente de incorporar procedente de esta entrega. Sus aportes corresponden a los sprints 2 y 3; los sprints 4 a 10 pertenecen al trabajo posterior del proyecto principal.

## Extracción conservada

En `artifacts/aportes-companero/` se conservaron únicamente los siete archivos añadidos identificados por la revisión y ocho archivos de diferencias respecto del respaldo previo, además de `comparacion.json` con rutas actuales y hashes SHA256. No se copiaron binarios, cachés ni la solución entera.

Los siete archivos están bajo `archivos-originales/`, conservando sus rutas de origen: Direcciones.cs, Negocios.cs, Categorias.cs, Servicios.cs, DireccionesNegocios.http, Probar-Direcciones-Negocios.ps1 y Probar-Servicios.ps1. El nombre de esa carpeta significa originales de esta extracción, no una entrega intacta del archivo RAR.

La copia revisada ya recibió nuestras correcciones antes de la integración. Por tanto, esta extracción conserva la versión revisada; no atribuye al compañero la validación del máximo de precio, la protección de domicilio ni las cuatro pruebas añadidas por esas correcciones. No se debe aplicar automáticamente ninguno de los parches sobre el proyecto actual: perdería trabajo posterior.

Las propuestas de caducidad a los 30 minutos, porcentajes de reembolso y turnos cada 15 minutos están en su documentación, no son funcionalidades adicionales pendientes. Fueron rechazadas por el propietario. La simulación local de pagos/comprobantes fue autorizada posteriormente por el propietario.

## Verificación de la reorganización

Se movieron 34 archivos, conservando byte por byte los archivos de código y HTTP (SHA256). Se mantuvieron los namespaces, los endpoints y las operaciones de concurrencia; solo se actualizaron las rutas documentales y la organización de la solución.

`dotnet build ConectaServicios.slnx` pasó después de reorganizar y después de eliminar las carpetas autorizadas. Ambas compilaciones: cero errores y cero advertencias. Los resultados están en `artifacts/compilacion-estructura.log` y `artifacts/compilacion-tras-limpieza.log`. La segunda compilación regeneró bin/ y obj/.

La compilación de API y MAUI posterior a la eliminación terminó con cero errores y advertencias (artifacts/compilacion-cierre-limpieza.log). Estructura y limpieza cerradas. No se ejecutaron migraciones ni semillas.

