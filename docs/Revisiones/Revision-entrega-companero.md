# Revisión de la entrega del compañero

Fecha de revisión, 25 de noviembre de 2026.

## Actualización tras las correcciones

El 25 de noviembre de 2026 se corrigieron los dos hallazgos, se ejecutaron dos pruebas por problema y se integró el trabajo en el proyecto original por autorización del propietario. El sprint 3 pasó de 14 a 18 grupos de comprobaciones. También pasaron cuentas, direcciones y reservas. El estado vigente es sprints 1, 2 y 3 terminados, con sprint 4 siguiente. El detalle de las cuatro pruebas está en Sprints-API.md.

El resto de este informe conserva la evaluación anterior a las correcciones. El script Comprobar-Hallazgos.ps1 de la carpeta de revisión corresponde a aquella reproducción. La prueba vigente de las correcciones es scripts/Probar-Servicios.ps1.

Se comparó ConectaServicios.rar con el proyecto principal al finalizar el sprint 1. La copia revisada está en artifacts/revision-companero/ConectaServicios. Se ejecutaron pruebas sobre bases temporales de SQL Server que se eliminaron al finalizar. La revisión aporta evidencia para decidir la integración.

Archivo recibido en C:/Users/Raifj/Downloads/ConectaServicios.rar. SHA256 2B1ED59B12A77AAD4E2C75D9D8335CEB4F8004638E632C136BA61AF7CDE1BFC0.

## Resultado

El compañero agregó implementación de los sprints 2 y 3. Sus pruebas pasan y la solución API y MAUI compila con cero errores y cero advertencias. El sprint 2 satisface los escenarios de aceptación revisados. El sprint 3 requiere corregir los hallazgos de integridad y validación descritos abajo para aprobar su cierre.

La evaluación es un sprint adicional validado y otro avanzado con correcciones pendientes. Sumado al sprint 1 previo, la copia tiene dos sprints validados y un tercero pendiente de cierre. El proyecto principal mantiene el sprint 1 como último integrado.

## Cambios encontrados

Se identificaron siete archivos nuevos y ocho modificados entre los archivos fuente y documentación. Los scripts SQL existentes son idénticos a los del proyecto principal.

| Archivo nuevo | Aporte |
| --- | --- |
| src/ConectaServicios.Api/Modulos/Negocios/Direcciones.cs | Consultas de ubigeos y alta, edición, eliminación y selección de dirección predeterminada propia. |
| src/ConectaServicios.Api/Modulos/Negocios/Negocios.cs | Negocio con primera sede en una transacción, gestión por propietario, sede principal, estados y protección de última sede activa. |
| src/ConectaServicios.Api/Modulos/Catalogo/Categorias.cs | Consulta pública y administración autorizada de categorías. Protege ámbitos y categorías referenciadas. |
| src/ConectaServicios.Api/Modulos/Catalogo/Servicios.cs | Alta, consulta y edición de servicios del negocio propietario. Protege duración y desactivación ante reservas comprometidas. |
| src/ConectaServicios.Api/SolicitudesHttp/DireccionesNegocios.http | Ejemplos manuales del sprint 2. |
| scripts/Probar-Direcciones-Negocios.ps1 | Pruebas del sprint 2, incluida concurrencia de desactivación de sedes. |
| scripts/Probar-Servicios.ps1 | Pruebas del sprint 3. |

Los ocho archivos modificados son Catalogo.cs, Program.cs, ApiClient.cs, HomePage.cs, Probar-Reservas.ps1, README.md, Sprints-API.md y ConectaServicios.slnx.

Catalogo.cs agrega detalle, filtros por negocio, categoría y precio, y paginación. La respuesta GET /api/servicios pasa de un arreglo a un objeto con items, total, pagina y tamanoPagina. ApiClient.cs y HomePage.cs se adaptan a ese contrato y añaden botones Anterior y Siguiente. La integración debe incorporar conjuntamente API, cliente y prueba de reservas.

## Hallazgos que requieren corrección

### P2 — Retirar domicilio puede invalidar una reserva pendiente

En Servicios.cs, líneas 82 a 88, la comprobación previa protege duración y desactivación, pero permite cambiar AdmiteDomicilio a false.

Se preparó una reserva domiciliaria pendiente válida en la base temporal y se llamó a PUT /api/negocios/{negocioId}/servicios/{servicioId} con admiteDomicilio=false. La API respondió 200. La reserva siguió vinculada a una dirección y el servicio pasó a rechazar esa modalidad.

La preparación de la reserva a domicilio se hizo por SQL porque su alta por API corresponde al sprint 5. El caso demuestra que la nueva edición del servicio puede invalidar datos admitidos por el esquema vigente. El criterio del sprint 3 exige proteger las reservas comprometidas.

Corrección propuesta: impedir retirar domicilio mientras existan reservas domiciliarias no finales, verificándolo dentro de la transacción. Incorporar una prueba específica.

### P2 — Precios fuera del rango SQL causan errores 500

Servicio.Precio es decimal(10,2), cuyo máximo positivo es 99999999.99. La validación de Servicios.cs, línea 129, comprueba signo y decimales, pero omite el límite superior. Crear un servicio con precio 100000000 devolvió 500.

El filtro GET /api/servicios?precioMin=100000000 también devolvió 500 porque sus parámetros usan precisión 10 y escala 2 sin validar el máximo. El mismo límite afecta a la edición de precios y al filtro precioMax.

Corrección propuesta: validar el rango en altas, ediciones y filtros y responder 400 para entradas incompatibles con el esquema. Añadir pruebas de los límites.

### Plan con reglas nuevas e inconsistencias de estado

La copia declara acordadas reglas que estaban pendientes en el plan del proyecto principal.

- Vencimiento de solicitudes a los 30 minutos.
- Límite de cancelación configurable por negocio.
- Reembolso total, nulo o porcentual y devolución de stock al cancelar.
- Inicios de turno en incrementos de 15 minutos.
- Pagos y comprobantes mediante simulación o sandbox, excluyendo proveedor real.

Estas declaraciones están en la documentación y requieren validación del propietario antes de incorporarlas al plan compartido. En esta entrega no hay implementación de esos flujos futuros.

Además, el encabezado marca los sprints 1 a 3 terminados, otro párrafo deja el 3 pendiente y la última fila del historial pide pruebas después de haber registrado el cierre. Conviene consolidar el estado tras corregir y verificar el sprint 3.

## Pruebas ejecutadas

| Verificación | Resultado |
| --- | --- |
| Probar-Cuentas.ps1 de la copia | 17 grupos satisfactorios. |
| Probar-Direcciones-Negocios.ps1 | 11 grupos satisfactorios. |
| Probar-Servicios.ps1 | 14 grupos satisfactorios. |
| Probar-Reservas.ps1 adaptado | Registro, catálogo paginado, turnos, respuestas concurrentes 201 y 409 y privacidad correctos. |
| Compilación completa de la copia | API y MAUI compilan con cero errores y cero advertencias. |
| Protección de duración y desactivación con reserva pendiente | Ambas operaciones devuelven 409. |
| Retirada de domicilio con reserva domiciliaria pendiente | Fallo reproducido, devuelve 200 y deja datos incompatibles. |
| Precio y filtro fuera de rango | Fallos reproducidos, devuelven 500. |

La prueba adicional queda en artifacts/revision-companero/Comprobar-Hallazgos.ps1, con salida de diagnóstico de la API en hallazgos-api.log. Ese script verifica la reproducción de los fallos observados y requiere actualizar sus expectativas después de corregirlos.

La compilación de MAUI verifica su código y recursos. La revisión de esta entrega no incluyó una demostración visual de todas sus pantallas.

## Recomendación de integración

Incorporar el trabajo después de corregir los dos hallazgos del sprint 3 y consolidar el plan. El sprint 2 es aprovechable con la evidencia obtenida. El cambio de contrato del catálogo requiere publicar juntos la API y el cliente MAUI adaptado. Los sprints 4 a 10 siguen pendientes.

