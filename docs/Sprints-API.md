# Plan y seguimiento de la API

Última actualización del seguimiento, 2 de diciembre de 2026.

### Revisión local de la integración `09bbea3`

- `main` avanzó a `09bbea3` sin conflictos. Se compiló la solución en salida aislada para API, MAUI Windows y MAUI Android con 0 errores y 0 advertencias. Los cambios de navegación y diseño se revisaron en código. Queda pendiente un recorrido visual de las nuevas pantallas.
- En bases temporales, Cuentas pasó 24 grupos y Compra Simulada aprobó la persistencia de avisos, lectura, rechazo y restitución de stock. El ciclo completo pasó 17 grupos y se detuvo al esperar 201/409 durante el alta de dos pedidos. La regla publicada da 201/201 y desplaza la competencia por stock a la aprobación del pago.
- En cinco corridas enfocadas, dos altas con la misma clave devolvieron 200/201 con el mismo ID. Para la última unidad, dos pagos simultáneos devolvieron 200/409, con stock final cero, una línea descontada, un pago aprobado y un evento. El 409 fue genérico en las cinco. El gráfico SQL de la quinta lo atribuye a un interbloqueo entre el descuento en `Producto` y la actualización de `StockDescontado`. Quedan pendientes la corrección de esa contención y la actualización de la suite integral.
- En esta instancia `.\SQLEXPRESS`, la consulta de la Demo principal encontró que faltan las tablas de 016 y 017. Las pruebas aplicaron las migraciones únicamente en temporales. Se verificaron notificaciones internas y correos pendientes en SQL. El envío SMTP sigue pendiente. Registros en `artifacts/revision-09bbea3/`.

### Formato del detalle de servicio — 2 de diciembre de 2026 (en ejecución)

- Aclaración del propietario: la comparación entre productos y servicios se refería a **cómo se ven sus fichas**, no a trasladar el carrito o el momento de pago. `ServicePage` adopta la jerarquía visual de producto: foto de 230 px, categoría/nombre/precio, datos esenciales, acción en el contenido, separadores, negocio, descripción y cabecera que pasa de transparente a turquesa al desplazarse. «Elegir horario» lleva a los turnos de la misma página; cada turno conserva profesional, sede y acción Solicitar. La búsqueda superior regresa al catálogo de servicios con el buscador enfocado.
- Se conserva el flujo de reserva existente: elegir turno exacto y esperar confirmación del prestador. La revisión visual y los toques en ejecución siguen pendientes; una compilación no los valida.

### Registro y menú del vendedor — 2 de diciembre de 2026 (en ejecución)

- El propietario distinguió el alta de cliente del alta de vendedor. La cuenta de cliente requiere aceptar términos y privacidad; activar el perfil de vendedor exige además aceptar condiciones de vendedor, publicación y gestión de pedidos. Se añadió `017_aceptaciones_cuenta.sql` para guardar tipo, versión `2026-12-02` y fecha UTC. La API rechaza las altas sin las casillas y registra perfil y aceptaciones en una misma transacción. Los textos visibles se recopilan en `docs/Condiciones-Demo.md` para esta demo; requieren revisión antes de un uso real.
- Bienvenida ofrece «Crear cuenta de vendedor» como recorrido de dos pasos: crear cuenta con aceptaciones de cliente y luego completar datos y aceptaciones de vendedor. Dejar el segundo paso mantiene la cuenta cliente. El avatar muestra «Panel del vendedor» solo a titulares o colaboradores; abre el negocio único directamente o permite escoger entre varios. El menú privado prioriza Pedidos, Productos y Notificaciones, seguido de las funciones existentes según permisos. Cliente y vendedor conservan menús separados.
- Verificación: API y MAUI Windows compilaron con cero errores y advertencias. `Probar-Cuentas.ps1` pasó 24 grupos en una base temporal, incluidos rechazo sin aceptación y persistencia de dos aceptaciones de cliente y tres de vendedor. `Probar-Compra-Simulada.ps1` volvió a pasar tras el cambio de registro. `Actualizar-Base.ps1` respaldó y verificó `ConectaServicios_Demo` (`ConectaServicios_Demo_pre014_20261202_000630_799.bak`) y aplicó 016 y 017; SQL confirmó ambas tablas y DBCC CHECKCONSTRAINTS sin errores. Las cuentas preexistentes no recibieron aceptaciones retroactivas. Pendiente recorrer visualmente el alta de dos pasos y el panel con cuentas de titular, colaborador y cliente.

### Compra, inventario y avisos — 1 de diciembre de 2026 (en ejecución)

- Aclaración posterior del propietario: el pago será **simulado**; como máximo se usará una pasarela falsa. No se requiere cobro real ni credenciales de una pasarela comercial. Se conserva la tarjeta de prueba y el endpoint de simulación existentes.
- Regla precisada por el propietario: para **productos**, siempre descontar existencias al aprobar el pago; para **servicios**, bloquear el turno desde la solicitud aunque el pago quede pendiente. La regla de stock no se aplica a los turnos de servicio ni cambia su aceptación por el prestador.
- Nuevo alcance pedido por el propietario: agregar productos al carrito, pagar con tarjeta, descontar inventario al completarse el pago y avisar en la app y por correo. El carrito y la tarjeta **de prueba** ya existían. Se cambió el descuento de stock: el pedido conserva precio y cantidad, pero la aprobación del pago simulado descuenta existencias en la misma transacción y marca `StockDescontado`; un pago sin stock responde 409 y permanece pendiente. La cancelación repone solo las unidades marcadas. Entregar exige pago aprobado.
- `016_notificaciones_compra.sql` crea avisos persistentes únicos por pago y cuenta. Al aprobar un pedido, se crean avisos para cliente y titular del negocio; `/api/notificaciones` permite ver los propios y marcarlos como leídos. La app ofrece «Notificaciones» en el menú de cuenta. Un servicio de fondo envía los avisos pendientes por SMTP y registra el envío. Configuración requerida en la API: `Correo__Host`, `Correo__Puerto` (587 por defecto), `Correo__Remitente`, `Correo__Usuario`, `Correo__Clave`. Sin esos valores, el aviso queda en la app y pendiente de correo. No almacenar credenciales en el repositorio.
- La solución de API y MAUI Windows compiló con 0 errores y 0 advertencias. `git diff --check` pasó. SQL Server en `localhost` no respondió en esta sesión, por lo que **no** se aplicó la migración ni se verificó el recorrido funcional, la idempotencia o el envío SMTP. Al retomar: iniciar SQL Server, aplicar `016_notificaciones_compra.sql` con `Actualizar-Base.ps1`, configurar un servidor SMTP de prueba, ejecutar compra pagada/rechazada/sin stock/cancelada y comprobar stock, aviso de ambas cuentas y correo. Este alcance no se marca terminado.
- Verificación posterior solicitada: `sqlcmd` pudo conectarse a `localhost` fuera del entorno aislado. `scripts/Probar-Compra-Simulada.ps1` creó y eliminó una base temporal marcada como demo, aplicó `016_notificaciones_compra.sql` y pasó siete comprobaciones SQL/API: dos pedidos pendientes conservan una unidad, solo un pago aprobado la descuenta, el segundo pago recibe 409, cliente y vendedor tienen un aviso único, el cliente marca el suyo como leído, un pago rechazado no cambia stock, y la cancelación repetida repone una sola unidad. Sin SMTP configurado, ambos correos permanecen pendientes en SQL. La API compiló con cero errores y advertencias.
- La regresión integral `Probar-CicloCompleto.ps1` llegó al caso de la última unidad y se detuvo porque todavía exige HTTP 201/409 al **crear** dos pedidos. Ahora ambos deben obtener 201 y competir al **pagar**. Falta actualizar ese test y ejecutar la regresión completa. Tampoco se ha probado un envío SMTP ni la interfaz MAUI en ejecución. La base Demo principal no se modificó.

## Estado actual

### Imágenes de catálogo y avatar — 30 de noviembre de 2026

- A petición del propietario, el menú del avatar incluye «Apariencia» con Sistema, Claro y Oscuro. La elección se aplica a `UserAppTheme` y se guarda en preferencias para el próximo inicio; la opción funciona también sin sesión. El tema del sistema sigue disponible. La compilación del proyecto MAUI terminó con cero errores y advertencias. Pendiente comprobar el cambio visual y la persistencia en ejecución desde Visual Studio.

- Corrección de paleta solicitada: el proyecto MAUI ahora usa coral `#C5482D`, crema `#FFF8F1`, superficies blancas y texto marrón `#352620`; en oscuro, coral claro `#FFB29B` sobre superficies cálidas `#2A2423`. Se actualizaron los estilos globales, colores explícitos de pantallas, tarjetas, icono y logo. `docs/Paleta-UI.md` registra usos y contrastes AA; el texto del botón principal alcanza 4.84:1 en claro y 9.45:1 en oscuro. `dotnet build` del proyecto MAUI terminó con cero errores y advertencias. Pendiente inspección visual de ambos temas iniciando el proyecto desde Visual Studio.

- Ajuste solicitado por el propietario: «Ubicación opcional» desaparece del encabezado de Inicio. La opción «Activar ubicación» / «Desactivar ubicación» vive en el menú del avatar, también accesible como invitado. Solo al activarla se solicita la ubicación del dispositivo; al desactivarla se retira el filtro cercano. El mapa ya no solicita ubicación por separado y solo muestra el selector de radio cuando la ubicación está activada. La compilación MAUI terminó con cero errores y cero advertencias. Pendiente comprobar el recorrido visual y el permiso del sistema en ejecución.
- El propietario aclaró que la referencia de uso es el proyecto MAUI en Visual Studio, no un ejecutable suelto. Se retiró el launcher temporal y README volvió a indicar el inicio desde `ConectaServicios.App.csproj` con compilación. `ConectaServicios.slnLaunch` ya incluye ese proyecto en el perfil «ConectaServicios completo». Pendiente comprobar visualmente la pantalla al iniciar el proyecto desde Visual Studio.

- El propietario señaló que los menús superior e inferior siguen sobredimensionados y que el turquesa aún se percibe azul. Se preparó la propuesta visual `artifacts/ui-propuesta/menus-calidos.png`: encabezado y navegación inferior más compactos, controles táctiles conservados y una identidad cálida coral/verde/crema. Es una maqueta para revisión; estos colores y tamaños nuevos aún no se implementaron en MAUI.

- Nuevo alcance solicitado: catálogo menos encajonado, sin indicador lateral de desplazamiento, paleta más viva y más elementos de demostración. `CatalogCard.xaml` presenta foto horizontal amplia, contenido aireado y sin borde dibujado; Inicio reduce márgenes laterales y oculta la barra vertical del `CollectionView`. La paleta de `docs/Paleta-UI.md` pasó a turquesa vivo, azul y coral con pares de texto WCAG AA calculados. Compilación MAUI: cero errores y advertencias. La aprobación automática rechazó abrir el ejecutable de la app mediante Computer Use; queda pendiente inspección visual en ejecución.
- Se creó `011_catalogo_demo.sql` y `Cargar-Imagenes-Demo.ps1`, ambos idempotentes. Sobre `ConectaServicios_Demo` en `localhost` se añadieron tres servicios ficticios y tres productos con stock al negocio existente, y seis imágenes JPEG generadas en `assets/catalogo/`. Antes se creó un respaldo COPY_ONLY/CHECKSUM y se verificó con RESTORE VERIFYONLY (`ConectaServicios_Demo_pre_catalogo_20261130_2.bak`). SQL Server confirmó 5 servicios y 3 productos activos, todos con imagen; la segunda ejecución conservó esos conteos y DBCC CHECKCONSTRAINTS terminó sin errores. Los nuevos servicios aún no tienen turnos generados; falta probar el recorrido visual y HTTP desde la app. El intento de consulta HTTP local aislada agotó el tiempo de espera; no se cuenta como verificación funcional.

- Referencia de movimiento pendiente de analizar: el usuario aportó un MP4 para mejorar la transición del catálogo. La vista Inicio usa un `Grid` contenedor y un `CollectionView`; al enfocar la búsqueda alterna `IsVisible` de paneles, sin transición animada. El navegador rechazó abrir el archivo local por su política de URL; falta una descripción del movimiento concreto o un medio autorizado para revisar los fotogramas antes de implementarlo. No se modificó el movimiento en este punto.

- El propietario aprobó aplicar la paleta de `docs/Paleta-UI.md`. Se activó el seguimiento del tema claro/oscuro del sistema y se cambiaron los estilos globales, los colores explícitos de las pantallas XAML y los colores usados desde C#. Las acciones principales usan texto blanco en claro y `#10212B` en oscuro para conservar contraste; navegación y panel se actualizan al cambiar el tema. La app compiló con cero errores y advertencias. Pendiente comprobar visualmente ambos modos en ejecución y las superficies con fotografías.

- A petición del propietario, el regreso visual de las pantallas secundarias se dejó como flecha sin la palabra «Volver»; mantiene la descripción accesible. Compilación MAUI: cero errores y advertencias. Se preparó `docs/Paleta-UI.md` con propuestas de modos claro y oscuro, contrastes AA calculados y distribución 60–30–10; la paleta está propuesta, todavía no aplicada a toda la app.

- Revisión de navegación del propietario: las pantallas secundarias abiertas con `Navigation.PushAsync` muestran ahora un botón visible «Volver»; se conservan los regresos propios de pago, confirmación, emisión y formularios para respetar sus bloqueos durante operaciones. El carrito oculta el selector y la acción cuando está vacío y la acción con productos se llama «Pagar» (abre la elección de recojo o entrega antes de confirmar el pedido). Se centraron el nombre y subtítulo bajo el logo de Bienvenida. Compilación MAUI: cero errores y advertencias. Pendiente recorrido visual y funcional por las pantallas secundarias.

- Corrección posterior solicitada por el propietario: el regreso de búsqueda ahora cierra el foco con protección contra la reapertura y recarga el catálogo. La ubicación es una línea compacta y opcional debajo del buscador en Inicio; el radio solo aparece en la vista de búsqueda después de obtener ubicación. Se sustituyó la antigua «C» por un símbolo de cuatro puntos conectados en el logo y el icono de la app, y se centró el logo en Bienvenida. Compilación MAUI: cero errores y advertencias. Pendiente validar visualmente y pulsar regreso en la app abierta.

- Referencias visuales del propietario: la primera captura representa Inicio con catálogo y navegación; la segunda, una vista de búsqueda enfocada con botón de volver y sugerencias; la tercera muestra que el logo seguía ausente en Bienvenida. Se cambió la referencia MAUI del SVG a `conecta_logo.png`, nombre del recurso rasterizado por Resizetizer. Al enfocar búsqueda se ocultan avatar, acceso a actividad, pestañas de catálogo, título y navegación inferior, se muestra el regreso y se mantiene el panel de sugerencias con ubicación y radio. Al volver reaparece Inicio. La app compiló sin errores ni advertencias. Pendiente validar la apariencia en ejecución.

- Revisión visual solicitada con capturas: en Bienvenida faltaba el logo porque `conecta_logo.svg` no estaba declarado como `MauiImage` en el proyecto. Se añadió esa declaración y el compilador generó las escalas PNG de Windows. En Inicio, «Usar mi ubicación» y el radio de 10/30/50/100 m se movieron al panel de sugerencias que aparece al enfocar la búsqueda; el botón usa ahora la altura y el estilo secundario de la paleta azul petróleo. Compilación MAUI: cero errores y advertencias. Pendiente comprobación visual con la app abierta.

- Se generaron fotografías ilustrativas para los dos servicios presentes en `ConectaServicios_Demo`: Consulta de fisioterapia (ID 1) y Sesión de movilidad (ID 2). Los JPEG finales están en `assets/catalogo/` y se insertaron en `dbo.Imagen` sin sobrescribir imágenes existentes. SQL Server verificó MIME `image/jpeg` y tamaños de 167738 y 157047 bytes. La tabla `Producto` contiene cero filas, por lo que no hay productos actuales a los que asignar imagen. Pendiente inspección visual en MAUI.

- El propietario confirmó que el servidor SQL de la base actual es `localhost`. Se actualizaron la conexión de desarrollo, los valores predeterminados de los scripts y las instrucciones de README. `sqlcmd -S localhost` confirmó `ConectaServicios_Demo` y `dbo.Imagen`. Las menciones históricas a `.\SQLEXPRESS` en este seguimiento describen verificaciones anteriores.

- Por solicitud del propietario se añadió `010_imagenes.sql`: una imagen JPEG, PNG o WebP de hasta 2 MB por producto, servicio o cuenta. Las rutas públicas GET permiten mostrarla; PUT multipart con campo `archivo` y DELETE requieren sesión. Solo el titular del negocio cambia imágenes de su catálogo y cada usuario cambia su avatar. La API comprueba la firma del archivo y limita su tamaño.
- En MAUI, la gestión de productos y servicios ofrece «Poner imagen»; la cuenta ofrece «Cambiar foto de perfil». El catálogo y el detalle del producto consultan la imagen. API y app compilaron con cero errores y advertencias.
- Se aplicó 010 a `ConectaServicios_Demo` en la instancia local predeterminada (`.`), que también tenía pendiente 009. `Actualizar-Base.ps1` creó y verificó el respaldo `ConectaServicios_Demo_pre009_20261130_160947_961.bak`. SQL Server confirmó `dbo.Imagen`, la columna de entrega de 009 y las tres restricciones de imagen. La instancia `.\SQLEXPRESS` no estuvo accesible; no se modificó. Pendiente prueba funcional de carga, reemplazo, eliminación y visualización desde MAUI con cuentas reales antes de cerrar esta ampliación.

- Plan aprobado por el usuario.
- Sprint siguiente: ninguno pendiente del alcance API acordado.
- Sprint en ejecución: ampliación de la app por roles, migración a XAML y búsqueda con mapa (autorizada el 29 de noviembre de 2026).
- Sprints terminados: 1 a 10; pagos y comprobantes con la simulación local autorizada.
- Próximo paso de la ampliación: decidir con el propietario qué hallazgos de Inicio, carrito y gestión entran en la demo y coordinar las correcciones con Giovanni.

## Base ya implementada

La API cubre cuentas, permisos, negocios, sedes, servicios, profesionales, agenda, reservas en local/domicilio, valoraciones, productos con stock y pagos/comprobantes simulados. SQL Server contiene 29 tablas tras 005_ciclo_completo.sql. La base principal actual es ConectaServicios_Demo en localhost y ya está actualizada.

La normalización y el recorrido inicial fueron trabajo previo. La implementación y evidencia actual se detallan en el seguimiento y en [Sprints-04-10-Entrega.md](Entregas/Sprints-04-10-Entrega.md). No confundir pagos/comprobantes simulados con integraciones comerciales reales.

## Reglas acordadas

1. El cliente selecciona servicio, profesional y turno exacto entre los libres.
2. La agenda muestra turnos libres, pendientes y confirmados sin revelar datos de otros clientes.
3. La solicitud queda PENDIENTE y bloquea provisionalmente el turno.
4. La cuenta del prestador dueño del negocio acepta o rechaza la solicitud.
5. La aceptación conserva el profesional y turno elegidos por el cliente.
6. Rechazo o cancelación liberan el turno para otra reserva y conservan la reserva anterior y su historial.
7. El horario del profesional es fijo y cada turno debe coincidir con la duración del servicio.
8. En productos, crear un pedido valida la disponibilidad actual sin descontar existencias. La aprobación del pago simulado descuenta stock de forma atómica; si ya no alcanza, el pago no se aprueba. La cancelación repone una vez las unidades efectivamente descontadas. En servicios, la solicitud bloquea provisionalmente el turno antes del pago.
9. Pagos y comprobantes forman parte del alcance aprobado.
10. Pruebas y documentación acompañan cada sprint. El último valida el sistema completo.

## Sprints

Los sprints 1 a 10 están implementados y verificados con el alcance acordado. Los criterios siguientes se comprobaron mediante pruebas reproducibles.

| Sprint | Alcance | Criterio de aceptación |
| --- | --- | --- |
| 1. Cuentas y permisos | Cuenta, Cliente, Prestador y Administrador. Consulta y edición del perfil, alta de prestador independiente o empresa, acceso por perfil y asignación interna autorizada de administradores. | Una cuenta puede ser cliente y prestador. Las operaciones y recursos ajenos están protegidos por permisos. |
| 2. Direcciones, negocios y sedes | Departamento, Provincia, Distrito, Direccion, Negocio, Sede y dirección predeterminada de Cliente. Crear negocio con primera sede y administrar sedes y estados. | El prestador crea su negocio operativo y administra sus sedes. Un negocio activo mantiene al menos una sede activa y se protege la propiedad de las direcciones. |
| 3. Servicios y categorías | Categoria y Servicio. Publicar, modificar y desactivar servicios con precio, duración y domicilio. Detalle, filtros y paginación del catálogo. | Los servicios publicados aparecen en el catálogo. Se rechazan categorías incompatibles y cambios que invaliden reservas comprometidas. |
| 4. Profesionales y agenda | Profesional, ProfesionalServicio, Horario y Turno. Profesionales con o sin cuenta, servicios asignados, horarios fijos, vigencias, generación y bloqueo de turnos. | La agenda muestra libres y ocupados. El cliente selecciona un profesional y turno libre. Se protegen los intervalos y las asociaciones entre negocios. |
| 5. Solicitudes, aceptación y cancelaciones | Reserva, ReservaDomicilio, EstadoReserva e HistorialEstadoReserva. Gestión por prestador, aceptación, rechazo, cancelación, historial y domicilio. Concurrencia con Version. | La solicitud ocupa el turno y el prestador acepta ese mismo turno. Rechazo o cancelación lo liberan. Quedan registrados actor y motivo. Las solicitudes simultáneas no duplican ocupación y el domicilio se guarda atómicamente. |
| 6. Valoraciones | Valoracion y Reserva. Alta de calificación y comentario, consulta y promedios por servicio o negocio. | El titular registra una valoración de 1 a 5 por reserva atendida. |
| 7. Productos y pedidos con stock | Producto, Categoria y Negocio. Pedido con cliente, cantidad, precio y estado. Administración del catálogo, stock y cancelación. | Crear el pedido valida stock sin descontarlo. La cancelación repone una sola vez las unidades que sí se descontaron tras un pago aprobado. |
| 8. Pagos | Simulación local autorizada, intentos de servicios y productos, eventos autenticados, estados y reembolso explícito. | Aprobar un pago de producto descuenta stock atómicamente o responde 409 si ya no alcanza. Los eventos repetidos no duplican efectos. Los intentos son trazables y no procesan dinero real. |
| 9. Comprobantes | Emisión local simulada, numeración, consulta privada, datos del emisor/receptor y reintentos. | Un pago aprobado permite generar un documento marcado sin validez tributaria, con numeración segura y sin duplicación. |
| 10. Validación y entrega integral | Recorridos completos, permisos, concurrencia, rendimiento, errores, OpenAPI, salud y configuración de despliegue. | El sistema se demuestra con datos nuevos mediante instrucciones reproducibles y comprobaciones integrales. |

## Decisiones de implementación y límites

- Se mantienen solicitudes pendientes hasta una decisión explícita. No hay vencimiento a los 30 minutos.
- Titular o prestador dueño pueden cancelar una reserva de servicio pendiente o confirmada indicando motivo. Solo el dueño acepta, rechaza o registra atención. No hay plazos ni porcentajes de penalización configurados.
- La cancelación de productos restituye únicamente las unidades descontadas por ese pedido, una sola vez. La cancelación no genera automáticamente reembolsos de dinero.
- El reembolso local es completo, explícito y lo registra el prestador. No se incorporó una política porcentual del compañero.
- Generar turnos requiere elegir servicio y rango de fechas dentro del horario fijo. Los intervalos avanzan exactamente la duración del servicio; los solapamientos existentes se omiten. No se impone una parrilla de 15 minutos. Para duraciones diferentes se publican intervalos no solapados.
- Se simulan pagos y emisión por elección del propietario. Integraciones reales con pasarelas y emisión tributaria quedan fuera de esta presentación.

El alcance de productos comprende catálogo, existencias globales, reserva y marcado simple de entrega por el prestador. Inventario por sede y logística de reparto quedan fuera de este alcance.

El 25 de noviembre el propietario rechazó las reglas adicionales propuestas por el compañero. El desarrollo sigue las reglas originales de este documento. Por elección explícita e independiente del propietario, pagos y comprobantes se implementarán mediante simulación local para la presentación. Las solicitudes pendientes permanecen hasta una decisión explícita y los turnos se generan según la duración del servicio.

## Seguimiento de ejecución

### Ampliación MAUI autorizada, 29 de noviembre de 2026 — en ejecución

- Cambio de alcance solicitado el 29 de noviembre: búsqueda superior predominante con sugerencias mientras se escribe; la lista del catálogo se oculta en ese estado. El radio cercano es de **10, 30, 50 o 100 metros**, no kilómetros. La ubicación del dispositivo es optativa y el filtro de distancia se aplica en la consulta paginada del mapa; sin permiso o coordenadas se informa al usuario. Se añadió selección de radio y búsqueda cercana en Inicio y Mapa. Pendiente prueba funcional con ubicación real y sedes de prueba a distancias conocidas.
- Menú cliente revisado: Inicio, Carrito, Reservas y Pedidos; la cuenta y gestión se abren desde el avatar. El carrito agrupa productos por negocio y confirma cada negocio por separado. Se añadió elección de recojo en sede activa o entrega a una dirección propia; la API guarda la modalidad y la dirección de entrega como copia, con migración `009_entrega_productos.sql`. El pago sigue disponible desde Pedidos; no se inventa un costo de envío. La API publica las sedes activas para recojo y el detalle del pedido muestra la modalidad al cliente y al prestador. Compilación API y MAUI: 0 errores y 0 advertencias con salida de verificación separada, porque los ejecutables ordinarios estaban abiertos. Pendientes: aplicar migración en base de prueba, verificar carrito, pago, permisos, idempotencia y navegación visual antes de dar este alcance por terminado.
- Intento de prueba aislada del carrito: `Preparar-Demo.ps1` no pudo conectar a `.\SQLEXPRESS` (instancia no accesible el 29 de noviembre). No se aplicó la migración a ninguna base. El punto de continuación es iniciar/verificar SQL Server, aplicar `009_entrega_productos.sql` mediante `Actualizar-Base.ps1` o `Preparar-Demo.ps1` en una base temporal, y comprobar recojo, dirección ajena, varios productos, pago e idempotencia. No afirmar que estos flujos estén verificados por la compilación.
- El carrito actual conserva productos durante la sesión abierta de la app; persistencia entre reinicios y actualización de precio/stock al reabrir quedan pendientes. El servidor valida precio y stock al confirmar.

- Nueva paleta aprobada: azul petróleo `#175A7A` como color principal, fondo `#F6F8FA`, texto `#173042` y superficies azul muy claro. El verde `#18794E` queda para estados positivos como disponibilidad; ámbar para pendientes y rojo para errores. Se actualizan recursos XAML, colores C# y símbolos SVG. Pendiente verificación visual; no se alteran estados ni reglas de negocio.

- Referencia visual de catálogo y detalle aportada por el propietario: el producto abre ahora `ProductDetailPage.xaml` con área visual, nombre, precio, stock, vendedor, descripción, productos relacionados y acción fija para iniciar el pedido. La lista mantiene tarjetas compactas. Se usan solo datos existentes; el área visual explica que la foto está pendiente del vendedor. No se muestran descuentos, ventas, calificaciones, cuotas, cupones, carrito, entrega ni atributos inventados. Compilación MAUI: 0 errores y 0 advertencias. Pendiente revisión visual y funcional del detalle.
- Alcance futuro necesario para la gestión del vendedor: fotos, atributos/variantes, datos de entrega y promociones requerirían contratos, almacenamiento y formularios nuevos. No están implementados ni se consideran verificados por este cambio.

- Catálogo cliente: servicios y productos usan ahora una tarjeta XAML específica con jerarquía de categoría, nombre, negocio o descripción, precio, duración o stock y una acción principal. El bloque visual usa un símbolo neutro porque la API no devuelve imágenes; no representa una fotografía del producto. Compilación MAUI con 0 errores y 0 advertencias antes del último ajuste de plantilla al alternar con Mi actividad; falta verificar ese ajuste y la apariencia visual.

- Interfaz cliente reorganizada por petición del propietario: Inicio abre servicios, Explorar conserva la búsqueda y el selector Servicios/Productos, Mi actividad reúne Reservas y Pedidos, y Cuenta presenta perfil, direcciones, pagos/comprobantes y acceso a Gestionar negocio solo cuando corresponda. El avatar superior abre las opciones de cuenta. Cambios en `HomePage.xaml` y su lógica; compilación MAUI con 0 errores y 0 advertencias. Pendiente recorrido visual y funcional con cuentas de distintos roles antes de cerrar esta ampliación.

- Identidad visual: se añadió un símbolo vectorial minimalista de conexión para Bienvenida e Ingreso/Registro, basado en la paleta verde existente. El avatar de la barra superior sigue reservado para la cuenta del usuario. Pendiente comprobarlo visualmente en la app.

- El propietario autoriza aplicar el orden propuesto: inventario real de operaciones, migración de las pantallas a XAML, ampliación de funciones por rol y búsqueda con mapa de ubicaciones comerciales.
- Se parte de `d821bfb`, sincronizado con GitHub. La app ya contiene pagos, comprobantes y panel; el cálculo anterior de nueve operaciones no describe esta versión.
- XAML contendrá diseños, controles, estilos y plantillas. C# conserva servicios, estado, comandos y coordinación de navegación. Se preservan idempotencia, permisos y avisos de simulación existentes.
- Mapa: mostrar únicamente direcciones comerciales publicables; las direcciones privadas de clientes no forman parte de la búsqueda. Las coordenadas ya existen en Direccion; no inventar posiciones para sedes sin coordenadas. Productos tienen stock por negocio, no por sede: mostrar ubicación del negocio sin afirmar disponibilidad por sede.
- Criterios de aceptación: compilación API/MAUI; todas las pantallas declaradas en XAML; inventario de operaciones con cobertura real y excepciones técnicas justificadas; flujos por rol con errores y concurrencia conservados; mapa con selección y estado sin ubicación; pruebas relevantes en bases temporales y revisión de navegación.
- Estado inicial: migración de nueve pantallas y componentes compartidos implementada, en verificación. Cobertura adicional y mapa pendientes. No se marca la ampliación terminada.
- Avance de implementación: nueve pantallas convertidas a pares `.xaml`/`.xaml.cs`; estilos y tarjetas compartidos en `Interfaz`; `CollectionPage` y `FormPage` en XAML con `FormViewModel`. Se incorporaron flujos de cuenta, direcciones y ubigeos, prestador, negocios/sedes, catálogo, profesionales/asignaciones, empleados, agenda, administración, reservas/pedidos, valoraciones y consulta de eventos/reembolsos mediante `GestionApp`. La revisión funcional de todos estos flujos sigue pendiente; presencia de código no equivale a cobertura verificada.
- Mapa implementado: `GET /api/catalogo/mapa`, consulta pública paginada de sedes comerciales, búsqueda por nombre/negocio/categoría, asociación de servicios a profesionales/horarios y exclusión de negocios/sedes no publicados. `MapaPage.xaml` permite seleccionar un resultado y ver su marcador OpenStreetMap, o dirección sin coordenadas. El mapa requiere Internet. Pendiente mejorar la navegación desde detalle de producto y verificar el mapa visualmente.
- Verificación realizada: API y MAUI compilaron con cero errores y cero advertencias tras incorporar gestión y mapa. Revisión visual de bienvenida y catálogo realizada con la habilidad computer-use. Se detectaron textos mal codificados en cuatro archivos migrados y se corrigieron en fuente; falta recompilar/reabrir para verificar esos textos.
- Pruebas: primer intento bloqueado por política de scripts; segundo con Windows PowerShell 5 interpretó mal UTF-8. Con PowerShell 7 (`pwsh -NoProfile -ExecutionPolicy Bypass`) pasaron los grupos de API/empleados previos al mapa y cuatro grupos del mapa: validaciones, coordenadas/asociación sin duplicación, proyección comercial y ausencia de coordenadas. La corrida no terminó: el fixture de `scripts/Casos-Mapa.ps1` intentó poner `Activa=0` en una sede principal y SQL rechazó correctamente `CK_Sede_PrincipalActiva`. Corregir el fixture creando/seleccionando una sede secundaria o cambiando coherentemente la principal, luego repetir el ciclo. Evidencia: `artifacts/ampliacion-app-pruebas.log` y `artifacts/ciclo-api.log`.
- Interrupción: el usuario detuvo Computer Use con Escape durante la apertura del mapa. No se realizaron más acciones de UI. La API iniciada para inspección usa la base principal solo para lecturas, en `http://localhost:5143`; su PID y logs están en `artifacts/ampliacion-api-ui.*`. No se aplicaron migraciones ni escrituras de negocio a la base principal durante este trabajo.
- Punto exacto de continuación: corregir el fixture del mapa; recompilar textos UTF-8; revisar flujos de formularios y navegación (incluidos errores, permisos, respuestas 204 y versiones concurrentes), estado actualizado de detalles de reserva tras guardar, consulta pública de turnos sin sesión, paginación administrativa y acceso a pagos desde Mi cuenta; elaborar el inventario exacto de operaciones con evidencia. Revisar/remover constructores de controles sin uso en `Ui.cs`/`RecordRow.cs`. Completar pruebas y QA visual antes de declarar cumplimiento. No se hicieron commit ni push.

#### Migración 009 y búsqueda del mapa verificadas el 30 de noviembre de 2026

- `009_entrega_productos.sql` separa con `GO` el alta de las cuatro columnas y la creación del CHECK. Ambos lotes pertenecen a la misma transacción. Una base temporal nueva completó los 43 grupos de `Probar-CicloCompleto.ps1 -Empleados`. La reaplicación en otra base temporal conservó el CHECK y la clave foránea de recojo habilitados y validados.
- `GET /api/catalogo/mapa` devuelve 200 y una página vacía cuando se omiten `latitud`, `longitud` y `radioMetros`. Con una ubicación incompleta o inválida devuelve 400 con detalle. Una ubicación válida mantiene la búsqueda por distancia. SQL Server calcula la distancia solo para sedes con coordenadas. El fixture de inactivación usa una sede secundaria.
- Dos corridas de `Probar-CicloCompleto.ps1 -Empleados -Mapa` pasaron 55 grupos cada una. Cuentas pasó 20, Direcciones y Negocios 13, y Servicios 21. Dos corridas de Reservas confirmaron 201/409 por turno compartido. La solución compiló en una copia aislada con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 y las 85 operaciones conservaron sus contratos.
- Tras las pruebas temporales se aplicó 009 en `ConectaServicios_Demo` con `Actualizar-Base.ps1`. El respaldo `ConectaServicios_Demo_pre009_20261130_110251_366.bak` se creó con `COPY_ONLY` y `CHECKSUM` y se comprobó con `RESTORE VERIFYONLY`. Las 31 tablas conservaron el conteo y el SHA-256 de los datos previos, incluido el seed 006. El CHECK de entrega y la clave foránea de recojo quedaron habilitados y validados. Evidencia en `artifacts/correccion-009-mapa/`.

#### Segunda revisión de Inicio, carrito y gestión del aporte de Giovanni

- Las correcciones de 009 y del mapa se compilaron en la copia real de la solución con cero errores y cero advertencias y se publicaron en `main` como `44728e4`. El padre directo sigue siendo el commit de Giovanni `d855dfa`. Para una base local que siga en 008 o donde haya fallado 009 corresponde ejecutar `Actualizar-Base.ps1` después de `git pull --ff-only`. Una base que ya tenga las cuatro columnas y el CHECK 009 habilitado y validado puede seguir usándose.
- En Windows se abrió el catálogo sin sesión. Reservas pidió iniciar sesión y luego cargó el listado. Se recorrió Inicio, Servicios, Productos, Carrito y Pedidos. Desde dos fichas distintas se añadieron Banda elástica y Cable USB-C. El carrito mostró dos negocios y S/ 38.00. El checkout del primer negocio mostró solo su producto y permitió elegir una sede activa. Se creó el pedido de recojo #7. Tras reentrar al catálogo, se pudo abrir ese pedido desde Pedidos, iniciar el pago simulado y aprobarlo por S/ 18.00. SQL confirmó el pedido y el pago aprobado.
- En el checkout a domicilio se abrió Mis direcciones, se cargaron Loreto, Maynas e Iquitos, se creó una dirección ficticia y se seleccionó al regresar. El pedido #8 guardó la dirección propia y la mostró en su detalle. Se verificó el acceso a Pagar de ese pedido. La aprobación a domicilio se ejecutó por HTTP con otra cuenta ficticia y otro pedido. Mi perfil se editó y se volvió a abrir con el nombre guardado. SQL confirmó ambos recorridos y la edición del perfil.
- Por HTTP se confirmó un recojo con dos productos del mismo negocio (201), repetición de la misma clave con el mismo ID (200), cambio de sede con la misma clave (409), rechazo de sede ajena (400), producto de otro negocio (409) y dirección ajena (400). El pedido con dirección propia devolvió 201, se listó en Pedidos y su pago simulado terminó aprobado. Se repitieron Cuentas (20), Direcciones y Negocios (13), Servicios (21) y ciclo con empleados (43 grupos, 85 operaciones). Estos scripts ejercitan la API. La revisión de pantallas de negocio/sedes, catálogo, profesionales, empleados, agenda y administración fue por código y acceso al menú.

| Gestión | Evidencia de esta revisión | Pendiente en la app |
| --- | --- | --- |
| Perfil | Edición, guardado y reapertura en Windows, PUT 200 y confirmación en SQL. | Probar datos inválidos y correo duplicado desde la pantalla. |
| Direcciones | Alta desde el checkout, ubigeos en cascada y selección de la dirección nueva en el pedido. | Verificar edición, predeterminada, eliminación y conflicto 409 desde la pantalla. |
| Negocios y sedes | Suite HTTP de alta, edición, principal y última sede activa. Lectura del formulario y sus llamadas. | Con acceso al menú, crear un negocio con su sede y editar o cambiar la principal. |
| Catálogo y profesionales | Suites HTTP de servicios, stock, profesionales y asignaciones. Lectura de formularios. | Publicar, editar y desactivar servicio/producto. Vincular y retirar una asignación de profesional. |
| Empleados y agenda | Suite HTTP con titular, roles delegados, revocación, horarios, turnos y bloqueos. Lectura de formularios. | Verificar acceso por rol, revocación y generación y bloqueo de turnos desde la app. |
| Administración | Suite HTTP de categorías y administradores. Con la cuenta administradora en Windows, el avatar abrió Mi cuenta sin acceso a Administración. | Con acceso al menú general, probar categoría y permisos con administrador y con cliente. |

- **Bloqueante para la demo.** En dos instancias de Windows, Inicio → Productos → escribir «Cable USB-C» → Buscar cerró el proceso. El fallo se observó dos veces. El código deja un `CancellationTokenSource` desechado al salir de la búsqueda vacía y llama a `Cancel()` después. Es la causa probable. El registro de eventos de Windows no aportó una traza de excepción.
- **Bloqueante para la demo.** Tras confirmar un pedido, «Ver pedidos» abre Bienvenida. Se observó con recojo y domicilio. Al reentrar después del recojo, el otro negocio desapareció del carrito. El pedido seguía disponible en Pedidos y se pudo pagar desde allí. `CartCheckoutPage` vuelve a la raíz de navegación y cada `HomePage` crea su propio carrito.
- **Bloqueante para una demo de gestión ampliada.** El avatar → «Mi cuenta y gestión» abre la sección Mi cuenta de Inicio. El titular llega al panel anterior por «Gestionar negocio» y el administrador no ve Administración. `GestionApp.OpenAsync()` contiene el menú ampliado y carece de una llamada de navegación. Perfil y direcciones tienen entradas independientes.
- **Importante.** El administrador sin perfil de cliente ve Mis direcciones. La API devuelve 403 y la pantalla muestra un error genérico. Las fichas de Banda elástica y Cable USB-C muestran «Negocio registrado» porque consultan el mapa sin ubicación para resolver el nombre del vendedor. El cambio rápido entre recojo y domicilio se revisó en el código. Una respuesta tardía podría reemplazar el selector con destinos de la modalidad anterior. Falta reproducirlo con red demorada.
- **Menor.** En la ventana compacta de Windows, los rótulos de algunos selectores de checkout y de ubigeo aparecen blancos sobre un fondo claro. «Confirmar productos» aparece dos veces en la misma pantalla.
- La prueba manual pendiente es repetir Buscar con texto, borrado y cambio de pestaña. En el carrito, probar dos negocios, cantidades y alternancia de modalidad con red lenta. Conectar el menú antes del recorrido manual de formularios que dependen de él. Esta revisión se realizó en Windows. Evidencia en `artifacts/revision-app-giovanni/`. La revisión queda registrada para decidir el alcance con el propietario.

#### Integración de Android en main

- El propietario autorizó integrar el avance `a773696` con un merge normal. La app conserva los temas, imágenes y el acceso opcional a ubicación desde el avatar. Android usa API mínima 24 y Windows mantiene su tamaño de ventana.
- Android Debug usa `http://10.0.2.2:5143` para el emulador. Android Release requiere configurar una URL HTTPS con `-p:ConectaServiciosApiUrl=…`.
- El script local de siete sedes se renombró a `012_coordenadas_sedes.sql` para conservar `010_imagenes.sql` y `011_catalogo_demo.sql`. La 012 requiere el seed 006 y queda fuera del actualizador automático. Se recuperaron los radios de 100 m, 500 m, 1 km y 5 km, con 100 m inicial y compatibilidad con los radios anteriores en la API.
- Merge `f362505` publicado con los dos historiales. La API compiló y MAUI compiló en Windows y Android, Debug y Release, con 0 errores y 0 advertencias. La restauración inicial de Release tardó 8 min 58 s. Los avisos `XC0022` se resolvieron declarando los tipos de los enlaces XAML existentes. Windows Release abrió su ventana. La inspección de APK y la prueba sobre ambos ensamblados confirmaron HTTP solo para `10.0.2.2:5143` en Debug y HTTPS en Release.
- En el Pixel 7 con API 36 se verificaron catálogo público, registro y login (200), permiso de ubicación denegado y concedido, cambio a tema oscuro y consulta del mapa a 100 m (200). En una base temporal con el seed 006, el pedido de recojo #4 devolvió 201 y su pago simulado #6 quedó aprobado por S/ 18.00. La reserva #9 devolvió 201 y quedó pendiente. El titular ficticio la confirmó por HTTP (200). Desde Mis reservas en Android se aprobó el pago simulado #7 por S/ 60.00. HTTP y SQL quedaron registrados en `artifacts/android/`.
- En el Pixel 7, la barra de navegación antigua tapa las pestañas de Inicio y se superpone con el área de estado del sistema. También oculta parte de los encabezados secundarios y el aviso «SIMULACIÓN LOCAL / Sin dinero real». Se usó el teclado del emulador para abrir el avatar y seleccionar Productos. «Ver pedidos» volvió a Bienvenida y se pudo continuar desde el catálogo. El recorrido conservó el diseño actual. Quedan pendientes el ajuste de áreas seguras y las verificaciones visuales en un teléfono físico.
- La revisión de 010 y 011 fue de solo lectura. 010 crea `dbo.Imagen`. 011 inserta una categoría y un catálogo adicional para el negocio de 003, sin publicar horarios. El orden propuesto es preparar el esquema y el seed 006, comprobar el negocio y la categoría que 011 identifica por ID, aplicar 010 y 011, cargar los JPEG y aplicar 012. Primero corresponde probar el orden en una copia y verificar el respaldo antes de aplicarlo en la instancia principal. En el recorrido del Pixel se usó una base temporal sin 010, 011 ni 012. El catálogo conservó los marcadores de imagen porque la API de imágenes encontró que faltaba `dbo.Imagen`.
- La consulta de solo lectura en este equipo encontró `ConectaServicios_Demo` en `.\SQLEXPRESS`, con el seed 006, siete sedes con coordenadas y sin la tabla `dbo.Imagen` ni los tres productos de 011. La conexión a `localhost` expiró. El emulador se probó con una cadena de conexión a la base temporal provista al proceso por `ConnectionStrings__ConectaServicios`.

#### Conexión local, arranque Windows y migración 010

- El propietario aprobó guardar la conexión de cada integrante en User Secrets. Se registró el identificador del proyecto API y se conservó el valor compartido de `appsettings.Development.json`. En este equipo, el perfil `http` usó `.\SQLEXPRESS` sin la variable `ConnectionStrings__ConectaServicios`. Salud y servicios respondieron HTTP 200.
- El perfil compartido «ConectaServicios completo» usa `http` para la API y `Windows Machine` para MAUI. Se verificó con F5 la ventana de escritorio y se repitieron salud y servicios (HTTP 200). La selección local de Visual Studio queda en el archivo `.csproj.user` excluido por Git.
- En una copia temporal restaurada de `ConectaServicios_Demo`, 010 dejó las tres restricciones CHECK habilitadas y validadas. `GET /api/imagenes/servicios/1` respondió 404 con la tabla vacía y 200 con un JPEG de prueba de 167738 bytes, verificado por SHA-256. Se eliminó la copia temporal.
- Se aplicó 010 a `ConectaServicios_Demo` en `.\SQLEXPRESS` tras verificar `ConectaServicios_Demo_pre010_20261130_193124_947.bak` con `COPY_ONLY`, `CHECKSUM` y `RESTORE VERIFYONLY`. Se conservaron la marca de 006, las coordenadas de las siete sedes y los conteos de las tablas previas. Las restricciones de imagen quedaron habilitadas y validadas. La tabla nueva quedó vacía y la ruta de imágenes devuelve 404 hasta cargar una foto.
- 011 y 012 quedaron pendientes. La 012 depende de 006 y de las siete sedes esperadas. El mapa respondió 200 en los radios de 100 m, 500 m, 1 km y 5 km para servicios y productos, con coordenadas en cada resultado. Se verificó el contrato HTTP. La evidencia está en `artifacts/correccion-vs-010/`.

#### Imágenes del catálogo de demostración

- El propietario pidió generar y cargar una imagen ilustrativa por cada ficha activa de `ConectaServicios_Demo` en `.\SQLEXPRESS`. Se generaron con ImageGen ocho fotos de servicios y seis de productos. Los 14 JPEG de 1536 × 1024 se guardaron en `assets/catalogo/demo-iquitos/`.
- Se insertaron las 14 imágenes en `dbo.Imagen` tras verificar el identificador, nombre y negocio de cada ficha. Los 14 GET devolvieron 200 con MIME `image/jpeg` y SHA-256 idéntico al archivo local. Se comprobó la carga visual en las pestañas Servicios y Productos de MAUI para Windows. La vista general y el log HTTP quedaron en `artifacts/imagenes-catalogo/`.

### Sprint 1 completado

- Consulta y edición del perfil propio con validación y unicidad de correo.
- Alta y edición de prestador independiente o empresa y coexistencia con Cliente.
- Login de cuentas activas con cualquier perfil y habilitación de Cliente para cuentas existentes.
- Políticas de cuenta activa, cliente, prestador y administrador comprobadas en SQL Server por petición.
- Asignación interna autorizada de administradores con cuenta asignadora y script local para inicializar el primero.
- Contrato OpenAPI y ejemplo Cuentas.http para ejecutar solicitudes en Visual Studio.
- Probar-Cuentas.ps1 terminó con 17 grupos de comprobaciones satisfactorios.
- Probar-Reservas.ps1 verificó la regresión de reservas, concurrencia y privacidad.
- Compilación de API y MAUI completa con cero errores y cero advertencias.

La guía y la evidencia están en [Sprint-01-Cuentas.md](Entregas/Sprint-01-Cuentas.md). Se decidió validar los perfiles contra la base en cada solicitud y usar una inicialización local explícita para el primer administrador. Los cambios utilizan el esquema existente. El primer administrador de la base principal requiere seleccionar la cuenta que ocupará ese rol. Las pruebas de administración se completaron en una base temporal.

### Sprint 2 completado e integrado

- Consulta jerárquica de departamentos, provincias y distritos.
- Alta, edición, eliminación y selección de dirección predeterminada propia.
- Creación de negocio junto con su primera sede activa y principal en una transacción.
- Administración de negocios y sedes por propietario, con estados y cambio de sede principal.
- Protección transaccional de la última sede activa, incluso ante desactivaciones simultáneas.
- OpenAPI y ejemplos en DireccionesNegocios.http.
- Probar-Direcciones-Negocios.ps1 pasó 11 grupos de comprobaciones.

### Sprint 3 completado e integrado

- Administración autorizada de categorías y protección de su ámbito y referencias.
- Alta, edición y desactivación de servicios del negocio propietario.
- Protección de duración, desactivación y retirada de atención a domicilio para reservas comprometidas.
- Detalle público, filtros por negocio, categoría y precio, y catálogo paginado.
- MAUI adaptado al nuevo contrato con navegación entre páginas.
- Precios de servicios entre 0.01 y 99999999.99, y filtros entre 0 y 99999999.99, con hasta dos decimales.
- Probar-Servicios.ps1 pasó 18 grupos, incluidos dos casos adicionales por cada fallo corregido.

| Caso nuevo | Resultado comprobado |
| --- | --- |
| Precios 1/2 | Alta y edición con 100000000 responden 400. Ambas aceptan 99999999.99 y el rechazo conserva los datos previos. |
| Precios 2/2 | Filtros precioMin y precioMax excesivos responden 400. Consultas en cero y en el límite superior responden 200 con resultados correctos. |
| Domicilio 1/2 | Una reserva domiciliaria PENDIENTE impide retirar esa modalidad con 409. La edición rechazada conserva el precio y la modalidad del servicio. |
| Domicilio 2/2 | Una reserva CONFIRMADA también impide retirarla. Al pasar a CANCELADA, el cambio responde 200 y se conservan la reserva, su precio acordado y los tres eventos históricos. |

La agenda, el domicilio y los cambios de estado de estas pruebas se preparan mediante SQL en la base temporal, porque sus flujos públicos corresponden a los sprints 4 y 5. La edición del servicio y las validaciones de precios se prueban por HTTP.

La integración incorpora los módulos y pruebas del compañero, sus cambios de catálogo y MAUI, y las correcciones. Utiliza el esquema existente. Regresiones verificadas antes de integrar, cuentas con 17 grupos, direcciones con 11, servicios con 18 y reservas con exclusividad 201/409 y privacidad. La prueba de servicios se repitió desde el proyecto original integrado. API y MAUI compilaron correctamente.

Al iniciar cada sprint, desglosar aquí sus tareas y actualizar el estado durante el trabajo.

### Sprints 4 a 10 completados

- Sprint 4: profesionales con/sin cuenta, asignaciones, horarios fijos sin solapamientos, turnos de duración exacta, bloqueo y consulta pública de ocupación. MAUI muestra libres y ocupados y permite solicitar solo libres.
- Sprint 5: creación domiciliaria atómica, gestión por propietario, confirmación/rechazo/cancelación, versiones e historial con actor y motivo. Índice único filtrado libera el turno conservando las reservas anteriores.
- Sprint 6: valoración única de una reserva atendida por su titular, consulta pública y promedio sin identidad del cliente.
- Sprint 7: catálogo de productos, pedidos con detalle y precio histórico, stock transaccional, clave de operación, entrega y cancelación idempotente.
- Sprint 8: pago simulado por servicio/producto, cálculo del monto desde la reserva, intentos, aprobación/rechazo, eventos repetibles y reembolso total explícito.
- Sprint 9: comprobante local con aviso visible sin validez tributaria, numeración por emisor/serie protegida en transacción y consulta privada.
- Evidencia: `Probar-CicloCompleto.ps1` pasó 14 grupos (dos por sprint 4 a 10); incluye concurrencia de reservas, stock y comprobantes, privacidad, salud y desactivación de simulación. OpenAPI expone 76 operaciones. Una muestra de 20 consultas de agenda promedió 4,9 ms en este equipo; no constituye una prueba de carga de producción.
- Sprint 10 cerrado: regresiones de cuentas (17), direcciones/negocios (11), servicios (18) y reservas iniciales satisfactorias. API y MAUI compilan con cero errores y advertencias. Base principal respaldada con COPY_ONLY/CHECKSUM, respaldo verificado y migración 005 aplicada/repetida sin duplicar estructuras. DBCC CHECKDB sin errores; 29 tablas, cero restricciones no confiables, cero solapamientos y cero turnos fuera de horario. API sobre base principal respondió 200 en salud y Swagger, esquema 005 y catálogo de dos servicios.
- Entrega y demostración documentadas en [Sprints-04-10-Entrega.md](Entregas/Sprints-04-10-Entrega.md). Ninguna implementación de sprint permanece pendiente dentro de la simulación autorizada. MAUI no incluye aún pantallas para todas las operaciones de administración, productos y cobro: esas funciones se presentan desde Swagger.

| Fecha | Cambio | Evidencia o punto de continuación |
| --- | --- | --- |
| 2026-11-23 | Plan y reglas guardados en el repositorio. | Pendiente iniciar sprint 1. No se implementaron funcionalidades al guardar este plan. |
| 2026-11-23 | Sprint 1 implementado y verificado. | 17 grupos de comprobaciones de cuentas satisfactorios, regresión de reservas correcta y compilación de ambos proyectos. Siguiente sprint 2. |
| 2026-11-25 | Revisada entrega externa en copia separada. | Sprint 2 validado en la copia y sprint 3 con correcciones pendientes. Integración pendiente. Véase Revision-entrega-companero.md. |
| 2026-11-25 | Corregidos ambos hallazgos e integrados los sprints 2 y 3 por autorización del propietario. | Dos pruebas por problema satisfactorias, regresiones correctas y comprobación desde el proyecto integrado. Siguiente sprint 4. |
| 2026-11-25 | Añadido Swagger UI con apertura automática desde Visual Studio. | HTTP/HTTPS apuntan a swagger. Verificados HTML, JavaScript, CSS y OpenAPI con 39 operaciones. Corregida la referencia de seguridad Bearer y reforzada la prueba de regresión, 17 grupos de cuentas satisfactorios. API compilada con cero errores y advertencias. |
| 2026-11-25 | Propietario autoriza completar los sprints, elige simulación local de pagos/comprobantes y rechaza reglas adicionales del compañero. | Alcance de sprints 8/9 actualizado; sin caducidad de 30 minutos, porcentajes configurables ni inicios cada 15 minutos. |
| 2026-11-25 | Completados e integrados sprints 4 a 10. | 14 grupos nuevos y regresiones 17/11/18 más reservas satisfactorios; API/MAUI compilados; 76 operaciones OpenAPI; respaldo y migración 005 de la base principal; salud HTTP verificada. Detalle en Sprints-04-10-Entrega.md. |


## Organización y limpieza posterior a la entrega

El 25 de noviembre de 2026 se reorganizaron 34 archivos en carpetas por funcionalidad, con namespaces intactos y contenido de código/HTTP idéntico por SHA256. Se actualizaron la solución y los enlaces documentales. API y MAUI compilaron con cero errores y advertencias antes y después de limpiar artifacts/nuget y bin/obj de ambos proyectos; la compilación regeneró bin/obj.

Se conservaron los SQL y scripts oficiales, logs, respaldos, .http y .user. Se extrajeron aportes puntuales en artifacts/aportes-companero. [Resumen de aportes](Revisiones/Aportes-companero-extraidos.md). El propietario confirmó la eliminación de artifacts/revision-companero y se completó: 977 archivos y 331,91 MiB de contenido retirados. Extracción y resumen conservados con verificación de hashes. API y MAUI compilan con cero errores y advertencias después de la eliminación. Estructura y limpieza cerradas.

## Seed de presentación aplicado y verificado

Se generaron siete hashes mediante PasswordHasher<Cuenta> de la API, verificando contraseña correcta e incorrecta sin conectar a SQL (evidencia: artifacts/seed-hashes-verificados.json). En esa preparación no se modificaron los SQL previos ni los scripts oficiales, y todavía no se habían aplicado datos.

El propietario rechazó la carga en dos etapas y el ajuste permanente de 004. Autorizó preparar en el propio seed un bloque histórico que desactive exclusivamente TR_Reserva_Registrar, inserte reservas ATENDIDA, historial pasado y valoraciones, y reactive inmediatamente el trigger. El bloque usa TRY/CATCH y una transacción; en caso de error se revierte primero la transacción para poder reactivar aun cuando XACT_STATE sea -1, y se relanza el error. No se modifica la definición del trigger ni se desactivan otras restricciones.

Se preparó [006_seed_presentacion.sql](../database/006_seed_presentacion.sql) completo y se mostró para revisión antes de ejecutarlo. Incluye datos para las 29 tablas: siete cuentas con hashes válidos, tres negocios, seis sedes, seis servicios, seis productos, cuatro profesionales, horarios fijos, 224 turnos futuros, tres turnos históricos, ocho reservas de servicio (tres históricas y cinco futuras), historiales, tres valoraciones, tres pedidos de productos, cinco intentos de pago, eventos, tres comprobantes simulados y un reembolso. El índice de ocupación queda activo: tres turnos futuros se ocupan, el rechazo libera otro y una reserva cancelada permite un nuevo cliente.

Validación realizada sin SQL Server: parser local Microsoft ScriptDom TSql160 sin errores de sintaxis; siete hashes del archivo coinciden con los generados/verificados con PasswordHasher<Cuenta>; se comprueba cobertura de INSERT para las 29 tablas y conservación por SHA256 de los cinco SQL previos y ocho scripts oficiales. Evidencias en artifacts/seed-sintaxis.json y artifacts/seed-revision-estatica.json. Esa revisión estática fue previa a la aprobación y ejecución registradas a continuación. No se añadió el seed a Preparar-Demo.ps1 ni al arranque de la API. La marca del seed evita repetir la carga y no renueva automáticamente las fechas futuras.

El propietario autorizó expresamente ejecutar 006 directamente contra ConectaServicios_Demo y prohibió reintentos si fallaba. Se ejecutó una única vez con sqlcmd, código de salida 0, después de crear/verificar un respaldo COPY_ONLY con CHECKSUM. No hubo errores ni reintentos. Evidencias: artifacts/resultado-seed006.json, artifacts/ejecucion-seed006.log y artifacts/respaldo-pre-seed006.log.

Comprobaciones posteriores por consultas independientes: 29 tablas y ninguna vacía; sys.triggers devuelve TR_Reserva_Registrar con is_disabled=0 (ENABLED); reservas históricas 8, 9 y 10 con calificaciones 5, 4 y 5, respectivamente, e historial PENDIENTE -> CONFIRMADA -> ATENDIDA con fechas crecientes. Fechas de atención en Perú: 20, 21 y 22 de noviembre de 2026 a las 10:00. Quedan 221 turnos distintos futuros libres del seed, del 26 de noviembre al 2 de diciembre de 2026. No hay triggers deshabilitados, restricciones no confiables, turnos solapados ni fuera de horario. Conteos y detalle en artifacts/verificacion-seed006.log; consulta reproducible en artifacts/verificar-seed006.sql.

API y MAUI compilan con cero errores y advertencias (artifacts/compilacion-post-seed006.log). Se inició y cerró una API temporal sobre la base principal para comprobar nueve GET: salud, Swagger, OpenAPI, categorías, servicios, turnos del servicio 3, agenda del servicio 3, productos y valoraciones del servicio 3. Todos respondieron 200; evidencia en artifacts/swagger-get-post-seed006.json. Para seguir probando, iniciar la API con el perfil http en Visual Studio y abrir http://localhost:5143/swagger. No se dejó un proceso de prueba ejecutándose.

## Reestructuración de la API por módulos

- Alcance acordado: separar endpoints, DTOs y servicio en cada módulo y mapear las 29 tablas como entidades EF Core. Las escrituras críticas de Reserva, Turno, Pago, EventoPago, ComprobanteTributario y ReservaProducto conservan sus transacciones y mecanismos explícitos de bloqueo, versión o idempotencia.
- Primer módulo implementado y verificado: Categorías. `dbo.Categoria` ahora es una entidad EF Core. El listado, el alta y la eliminación usan EF Core. La edición conserva SQL directo para bloquear la categoría con `UPDLOCK, HOLDLOCK` y comprobar las referencias a Servicio y Producto. EF guarda la edición dentro de la misma transacción `Serializable`.
- Verificación: API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. La única diferencia entre los documentos completos es el puerto de la API temporal en `servers[0].url`. Se mantienen las 76 operaciones, incluidas las cinco de Categorías.
- `Probar-Servicios.ps1` pasó 21 grupos en una base temporal que se comprobó eliminada al terminar. Las dos claves foráneas devuelven 409 con el mensaje anterior. En las dos ejecuciones concurrentes se observaron ambos resultados compatibles: edición 200 y asignación 400, o edición 409 y asignación 201.
- Evidencia en `artifacts/reestructuracion-categorias/`: diff completo, registros de compilación, comparación OpenAPI, salida de la regresión y comprobación de limpieza. El propietario aprobó Categorías y autorizó continuar con el siguiente módulo.

### Ubigeos implementado y verificado

- Orden de menor a mayor riesgo: Ubigeos, catálogo público y Salud son consultas o infraestructura. Autenticación, Cuentas y Prestadores tienen escrituras acotadas. Direcciones, Profesionales, Administradores, Valoraciones, Negocio/Sede, Servicios y el catálogo de Productos requieren conservar reglas que afectan a varios registros. Al final quedan Agenda/Turnos, Reservas, pedidos de productos con stock, Pagos y Comprobantes. El catálogo de Producto se distingue de los movimientos de stock, que permanecen en la transacción de pedidos.
- Se extrajeron de `Direcciones.cs` las tres rutas públicas de Ubigeos a `UbigeosEndpoints.cs`, sus contratos a `UbigeosDtos.cs` y sus consultas LINQ a `UbigeosServicio.cs`. Departamento, Provincia y Distrito ahora son entidades EF Core con las claves de longitud fija y relaciones del esquema vigente. Las rutas y escrituras de Direcciones conservan su implementación.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 en ambas versiones. Los documentos son idénticos al normalizar el puerto local de prueba y conservan las 76 operaciones, incluidas las tres rutas públicas de Ubigeos.
- `Probar-Direcciones-Negocios.ps1` pasó 12 grupos en SQL Server. Comprueba la jerarquía, los 400 con el mensaje original, las listas vacías con 200 para códigos válidos sin coincidencias y la regresión de direcciones y última sede activa. Se verificó que la base temporal quedó eliminada.
- El diff, la compilación, la comparación de OpenAPI y la salida de las pruebas están en `artifacts/reestructuracion-ubigeos/`. El propietario aprobó el orden de riesgo y autorizó continuar con el catálogo público tras confirmar la regresión de Direcciones.

### Catálogo público implementado y verificado

- Las tres rutas públicas se registran en `CatalogoEndpoints.cs`. Sus contratos se movieron a `CatalogoDtos.cs` y las consultas SQL parametrizadas a `CatalogoServicio.cs`. El servicio se registra por petición en `Program.cs`. El mapeo de entidades queda para los módulos correspondientes.
- `Catalogo.cs` conserva `DesdeTurnosDisponibles` en la misma ubicación. Se comprobó que el fragmento es idéntico y que `Reservas.cs` conserva su SHA-256. La lectura de turnos y el alta de reservas siguen usando la misma regla de disponibilidad.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 en ambas versiones. El documento completo conserva las 76 operaciones y solo difiere el puerto local de prueba.
- `Probar-Servicios.ps1` pasó 21 grupos. `Probar-Reservas.ps1` confirmó 201 y 409 para dos solicitudes simultáneas del mismo turno, la desaparición del turno ocupado del catálogo y la consulta privada de la reserva. Se verificó la eliminación de las dos bases temporales.
- Diff y registros completos en `artifacts/reestructuracion-catalogo/`. El propietario aprobó el catálogo y el plan de Autenticación, Cuentas y Prestadores. Autorizó aplicar solo Autenticación antes de la siguiente revisión.

### Autenticación implementada y verificada

- Las rutas de registro e ingreso, los contratos y la lógica se separaron en `AutenticacionEndpoints.cs`, `AutenticacionDtos.cs` y `AutenticacionServicio.cs`. Cuenta y Cliente ya eran entidades EF Core. Ahora están en archivos propios y mapean las fechas UTC generadas por SQL Server y la dirección predeterminada opcional de Cliente. El alta conserva una sola llamada a `SaveChangesAsync` para guardar ambas filas y el inicio de sesión usa EF Core para consultar y, cuando corresponde, renovar el hash.
- `IdCuenta()` pasó a `Seguridad/IdentidadCuenta.cs` con la misma firma, cuerpo y namespace `ConectaServicios.Api`. Los 24 archivos comunes de `Modulos/` conservaron su SHA-256. El inventario registra únicamente la retirada de `Autenticacion.cs` y la incorporación de sus tres reemplazos.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 en ambas versiones. El documento conserva las 76 operaciones, incluidas las dos rutas públicas de Autenticación, y solo difiere el puerto de prueba.
- Regresiones en SQL Server: Cuentas pasó 17 grupos, Direcciones y Negocios 12, Servicios 21 y Reservas confirmó el resultado 201/409, la privacidad y la exclusión del turno ocupado del catálogo. Se verificó la eliminación de las cuatro bases temporales.
- El diff, los inventarios SHA-256 y los registros completos están en `artifacts/reestructuracion-autenticacion/`. El propietario aprobó Autenticación y autorizó aplicar Cuentas.

### Cuentas implementado y verificado

- Las tres operaciones de cuenta propia se separaron en `CuentasEndpoints.cs`, `CuentasDtos.cs` y `CuentasServicio.cs`. La edición de `Cuenta` sigue usando EF Core y la activación ahora inserta la entidad `Cliente` por `CuentaId` con EF Core. La relación con `Cuenta` es obligatoria en el modelo. La consulta del perfil conserva el SQL directo que proyecta en una sola lectura los tres perfiles vigentes.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 en ambas versiones. El contrato conserva las 76 operaciones, incluidas las tres de Cuentas protegidas con Bearer, y solo difiere el puerto local de prueba. Los otros 26 archivos de `Modulos/` conservaron su SHA-256.
- `Probar-Cuentas.ps1` pasó 18 grupos. La activación devolvió 201 con `Location: /api/cuenta` y el duplicado devolvió 409 con el mensaje original. Dos activaciones simultáneas devolvieron 201 y 409 y dejaron un solo perfil. Direcciones y Negocios pasó 12 grupos, Servicios pasó 21 y Reservas confirmó 201/409, privacidad y exclusión del turno ocupado. Se comprobó la eliminación de las cuatro bases temporales.
- Diff y registros completos en `artifacts/reestructuracion-cuentas/`. El propietario aprobó Cuentas y autorizó aplicar Prestadores. Confirmó que dispone de una semana y que se mantiene el ritmo de un módulo o dos módulos simples por vez, con las verificaciones completas.

### Prestadores implementado y verificado

- Las tres operaciones se separaron en `PrestadoresEndpoints.cs`, `PrestadoresDtos.cs` y `PrestadoresServicio.cs`. `dbo.Prestador` ahora es una entidad EF Core. El alta usa `SaveChangesAsync`, la consulta usa LINQ y la edición emite un solo `UPDATE` con `ExecuteUpdateAsync` filtrado por la cuenta titular. SQL Server genera la fecha de alta y el DTO la devuelve en UTC con desplazamiento `+00:00`. Los índices únicos del esquema resuelven los conflictos de documento y RUC. La autorización por petición conserva el SQL directo de la política compartida.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200 en ambas versiones. El contrato conserva las 76 operaciones, incluidas las tres de Prestadores protegidas con Bearer. Solo difiere el puerto local de prueba. Los otros 28 archivos de `Modulos/` conservaron su SHA-256.
- `Probar-Cuentas.ps1` pasó 19 grupos. Se verificaron `Location`, la fecha UTC, el 409 y el mensaje al editar con documento duplicado, la conservación del perfil tras el conflicto y el resultado 201/409 en altas concurrentes con el mismo documento. Direcciones y Negocios pasó 12 grupos, Servicios pasó 21 y Reservas confirmó 201/409 y privacidad. Se verificó la eliminación de las cuatro bases temporales.
- Diff, inventarios SHA-256 y registros completos en `artifacts/reestructuracion-prestadores/`. El propietario aprobó Prestadores, cerró el Grupo 2, aprobó las tres rondas del Grupo 3 y autorizó implementar la Ronda 1.

### Grupo 3, Ronda 1 implementada y verificada

- Direcciones, Administradores y Valoraciones tienen archivos separados para endpoints, DTOs y servicio. `dbo.Direccion`, `dbo.Administrador` y `dbo.Valoracion` son entidades EF Core. Direcciones migró el listado, la validación de distrito, el alta y la edición. Administradores migró el listado paginado. Valoraciones conserva el origen SQL parametrizado de la consulta y usa EF Core para proyectar, contar, calcular el promedio y paginar.
- Se verificaron los bloques de SQL directo al normalizar los nombres de parámetros. Direcciones conserva el cambio condicional de predeterminada y el borrado con limpieza previa en la misma transacción `Serializable`. Administradores conserva el `INSERT … SELECT` con `HOLDLOCK`. Valoraciones conserva el `INSERT … SELECT` condicionado al titular, con el trigger y la clave primaria vigentes.
- Compilación de API y MAUI con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. El documento conserva las 76 operaciones, incluidas las nueve de esta ronda, y solo difiere el puerto local de prueba. Los 28 archivos de `Modulos/` ajenos a esta ronda conservaron su SHA-256. Se registraron por separado los hashes antes y después de `Agenda.cs`, `Reservas.cs`, `Pagos.cs` y `Productos.cs`.
- `Probar-Cuentas.ps1` pasó 19 grupos, `Probar-Direcciones-Negocios.ps1` pasó 12, `Probar-Reservas.ps1` comprobó 201/409 y privacidad, y `Probar-CicloCompleto.ps1` pasó 16. La prueba automatizada de Direcciones confirmó 409 y reversión de la limpieza de la predeterminada. Valoraciones comprobó titularidad, atención, unicidad, promedio y paginación sin datos de identidad. Se verificó la eliminación de las cuatro bases temporales. Diff y registros en `artifacts/reestructuracion-grupo3-ronda1/`.
- El propietario aprobó la Ronda 1 y autorizó la Ronda 2 con verificación SHA-256 específica de los cuatro consumidores.

### Grupo 3, Ronda 2 implementada y verificada

- Negocio/Sede y Profesionales tienen archivos separados para endpoints, DTOs y servicio. `Negocio`, `Sede`, `Profesional` y `ProfesionalServicio` son entidades EF Core. Negocio/Sede usa LINQ para listados, detalle y conteo de sedes activas. Sus escrituras conservan las cuatro transacciones `Serializable`, el orden de bloqueos y los bloques SQL de alta atómica, última sede activa y cambio de principal.
- Profesionales usa EF Core para consultas, alta y edición, dentro de las transacciones acordadas. El SQL directo conserva el bloqueo del negocio, la comprobación de reservas comprometidas y las operaciones de asignación y retiro. Se probaron asignación repetida, servicio ajeno, edición y retiro bloqueados con 409, y listado con y sin cuenta.
- `Modulos/Negocios/Negocios.cs` contiene los tres auxiliares compartidos. Se compararon la firma y el cuerpo de `BloquearNegocio`, `EsPropietario` y `Escalar` con la referencia. Los 35 archivos comunes de `Modulos/` conservan su SHA-256. `sha256-consumidores.csv` registra la igualdad antes y después para `Agenda.cs`, `Reservas.cs`, `Pagos.cs` y `Productos.cs`.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. Se conservan las 76 operaciones, incluidas las 13 protegidas de esta ronda, y solo difiere el puerto local de prueba.
- Direcciones y Negocios pasó 13 grupos, Ciclo Completo pasó 19, Cuentas pasó 19, Servicios pasó 21 y Reservas confirmó 201/409 y privacidad. Las dos desactivaciones simultáneas devolvieron 200/409 y el cambio de principal dejó una sola sede principal. Se verificó la eliminación de las cinco bases temporales. Diff y registros en `artifacts/reestructuracion-grupo3-ronda2/`.
- El propietario aprobó la Ronda 2 y autorizó Servicios y Producto-catálogo como última ronda del Grupo 3. El Grupo 4 requiere revisar primero su plan completo.

### Grupo 3 cerrado con la Ronda 3 verificada

- `Servicio` y `Producto` son entidades EF Core. Las altas y los listados propios usan EF Core. Ambas altas mantienen las validaciones y transacciones existentes. Las ediciones conservan los bloqueos y el SQL directo que protege reservas, categoría y stock. La búsqueda pública de productos conserva `CHARINDEX`. `Servicios.cs` contiene `PrecioMaximo`.
- Los 40 archivos de `Modulos/` fuera del alcance conservaron su SHA-256. `Agenda.cs`, `Reservas.cs` y `Pagos.cs` coinciden también con las rondas anteriores. El archivo `Productos.cs` cambia de hash al extraer el catálogo. Se compararon por separado los DTOs, el registro de rutas y los métodos de pedidos, que son idénticos antes y después. El CSV de consumidores y la verificación de los fragmentos están en `artifacts/reestructuracion-grupo3-ronda3/`.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI respondieron 200. Se conservan las 76 operaciones, incluidas las siete de esta ronda. La única diferencia del documento es el puerto local de prueba.
- Servicios y Ciclo Completo pasaron 21 grupos cada uno, Cuentas pasó 19, Direcciones y Negocios pasó 13 y Reservas confirmó 201/409 y privacidad. Producto-catálogo verificó búsqueda, listado y rechazo 409 al cambiar el control de stock con un pedido pendiente. El ciclo confirmó competencia por la última unidad y devolución única. Las cinco bases temporales quedaron eliminadas.

### Grupo 4, orden de entregas y plan de Reservas

- El propietario autorizó Agenda/Turnos como entrega independiente. El orden es Agenda/Turnos, Reservas como entrega separada, Pedidos y finalmente Pagos/Comprobantes. Las escrituras críticas conservarán el SQL directo, el aislamiento, los bloqueos, las versiones, las claves de idempotencia y los triggers del esquema vigente.
- La separación de endpoints, DTOs y servicios deberá preservar primero los contratos y los cuerpos del SQL crítico. Mantener `Catalogo.DesdeTurnosDisponibles`, los auxiliares de `Negocios.cs` y `Servicios.PrecioMaximo` en sus archivos. Mantener las firmas de los auxiliares de `Pagos.cs` usados por Comprobantes durante su separación.
- Para la futura entrega de Reservas, las lecturas de entidades usarán `AsNoTracking()` y la versión se comprobará en SQL bajo los bloqueos existentes. Tras la escritura directa se hará una consulta nueva para construir la respuesta.
- En el cambio de estado, `SESSION_CONTEXT` y el `UPDATE` seguirán en el mismo lote. Se abrirá explícitamente la conexión de `ReservasDb` antes de la transacción y se mantendrá abierta hasta limpiar `CuentaId` y `Motivo` en la misma sesión tras confirmar o revertir, incluso al cancelar la petición. Esto evita que EF vuelva a abrir la conexión implícitamente antes de la limpieza. Las lecturas ajenas a ese bloque pueden usar otra sesión.
- Al entregar Reservas se repetirán al menos dos veces consecutivas `Probar-Reservas.ps1`. Al entregar Pagos se repetirán al menos dos veces consecutivas sus pruebas de concurrencia. Cada entrega conserva la verificación completa de compilación, OpenAPI, SHA-256, SQL crítico, regresiones y limpieza de bases temporales.

### Grupo 4, Agenda/Turnos implementado y verificado

- Agenda se separó en `AgendaEndpoints.cs`, `AgendaDtos.cs` y `AgendaServicio.cs`. `Horario` y `Turno` son entidades EF Core. El listado de horarios usa LINQ sin tracking. Las escrituras y la agenda pública conservan los siete bloques SQL anteriores y las tres transacciones `Serializable`.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI responden 200 antes y después. Se conservan las 76 operaciones y los seis endpoints de Agenda. OpenAPI solo difiere en el puerto local. Los otros 47 archivos de `Modulos/` conservan su SHA-256, incluidos `Reservas.cs`, `Productos.cs`, `Pagos.cs` y `Comprobantes.cs`.
- Ciclo Completo pasó 23 grupos, Servicios 21, Direcciones y Negocios 13, Cuentas 19 y las dos corridas consecutivas de Reservas confirmaron 201/409 y privacidad. La prueba nueva de Agenda comprobó que dos generaciones simultáneas devuelven 0 y 6 turnos y dejan exactamente seis. Se verificó la eliminación de las seis bases temporales.
- Evidencia en `artifacts/reestructuracion-grupo4-agenda/`. El propietario aprobó Agenda/Turnos y autorizó Reservas como entrega independiente.

### Grupo 4, Reservas implementado y verificado

- Reservas se separó en `ReservasEndpoints.cs`, `ReservasDtos.cs` y `ReservasServicio.cs`. `Reserva`, `ReservaDomicilio`, `EstadoReserva` e `HistorialEstadoReserva` son entidades EF Core. `Reserva.Version` se mapea con `IsRowVersion()`. El historial se lee con LINQ y `AsNoTracking()`. Las consultas de reserva proyectan DTO sin seguimiento.
- `Reserva` y `ReservaDomicilio` conservan el alta atómica por SQL directo, la condición de disponibilidad del catálogo y el índice que arbitra la ocupación del turno. El cambio de estado comprueba la versión leída por SQL con `UPDLOCK,HOLDLOCK` bajo la misma transacción. La respuesta se vuelve a consultar después del `commit`.
- `ReservasDb` abre explícitamente la conexión antes de la transacción. `CuentaId`, `Motivo` y el `UPDATE` se envían en un lote que ejecuta el trigger del historial. Una vez finalizada la transacción, ambas claves se limpian en la misma sesión abierta con un token independiente de la petición. Si se pierde la sesión, se cierra la conexión sin intentar limpiar otra. La lectura de respuesta puede usar otra sesión.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron HTTP 200 antes y después. El documento sigue con 76 operaciones y las seis rutas de Reservas conservan Bearer. La comparación solo necesitó normalizar el puerto local. Los otros 49 archivos de `Modulos/` conservaron sus SHA-256, incluidos Agenda, Productos, Pagos y Comprobantes. Se conservaron los ocho fragmentos de SQL comparados al normalizar la sangría.
- `Probar-CicloCompleto.ps1` pasó 26 grupos. Dos cambios con el mismo `rowversion` devolvieron 200 y 409. La versión del 200 coincidió con SQL Server y el historial guardó actor y motivo en la confirmación y la cancelación. El listado del negocio devolvió 200 al titular, 404 al prestador ajeno y 403 al cliente. Las dos corridas consecutivas de `Probar-Reservas.ps1` dieron 201/409 y confirmaron la privacidad. Servicios pasó 21 grupos, Direcciones y Negocios 13, y Cuentas 19.
- Una prueba instrumentada con el servicio real comprobó el mismo `@@SPID` en la escritura y en la limpieza de las dos claves tras commit, fallo simulado y cancelación simulada después del `UPDATE`. El fallo y la cancelación revirtieron estado, versión e historial. Se verificó la eliminación de las bases temporales de las pruebas.
- Evidencia en `artifacts/reestructuracion-grupo4-reservas/`. El propietario aprobó Reservas y autorizó Pedidos con dos corridas consecutivas de la prueba por la última unidad.

### Grupo 4, Pedidos implementado y verificado

- Se crearon `PedidosEndpoints.cs`, `PedidosDtos.cs` y `PedidosServicio.cs` en `Modulos/Productos/` y se retiró `Productos.cs`. `ReservaProducto`, `DetalleReservaProducto` e `HistorialReservaProducto` son entidades EF Core. Se mapean `Version` con `IsRowVersion()`, `ClaveOperacion` como clave alternativa y la clave compuesta del detalle. El detalle visible usa LINQ con `AsNoTracking()`. Las cabeceras siguen siendo proyecciones SQL sin seguimiento y se vuelven a consultar después del `commit`.
- El alta, la comprobación de `ClaveOperacion` y sus líneas, el bloqueo del negocio y los productos con `UPDLOCK,HOLDLOCK`, el movimiento de stock, la inserción del detalle, el cambio de estado condicionado por `Version` y el historial conservan los diez bloques SQL y la consulta de líneas dentro de las dos transacciones `Serializable` existentes. La restricción única sigue respaldando la idempotencia.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. El documento solo difiere por el puerto local y conserva las 76 operaciones y las cinco rutas de Pedidos con Bearer. Los otros 51 archivos de `Modulos/` conservaron su SHA-256, incluidos Agenda, Reservas, Pagos y Comprobantes.
- `Probar-CicloCompleto.ps1` pasó 28 grupos en cada una de dos corridas consecutivas. En ambas, la última unidad dio 201 y 409, stock 0 y una sola fila de pedido, detalle e historial. Dos solicitudes simultáneas con la misma `ClaveOperacion` dieron 201 y 200 con el mismo ID y versión, y cambiar la cantidad con esa clave devolvió 409. La cancelación devolvió la versión persistida, repuso el stock una sola vez y un carrito inválido revirtió el alta y el descuento.
- `Probar-Reservas.ps1` pasó dos veces consecutivas. Servicios pasó 21 grupos, Direcciones y Negocios 13, y Cuentas 19. Se verificó en SQL Server la eliminación de las siete bases temporales.
- Evidencia en `artifacts/reestructuracion-grupo4-pedidos/`. El propietario aprobó las pruebas de concurrencia de Pedidos. Las capturas OpenAPI anteriores a Categorías y a Pedidos ya declaraban solo 200 para `POST /api/reservas-productos`. El código original devolvía 201 al crear y 409 ante stock insuficiente. El propietario autorizó corregir la respuesta documentada en el cierre de la API.

### Grupo 4, plan de Pagos y Comprobantes aprobado

- En `Modulos/Cobros/`, separar `PagosEndpoints.cs`, `PagosDtos.cs` y `PagosServicio.cs`. Mantener `Pagos.Buscar`, `Pagos.Origen`, `Pagos.Acceso` y `Pagos.SoloSimulacion` en `Pagos.cs` con sus firmas para ambos módulos. Agregar `Pago`, `EventoPago` y `Reembolso` al modelo EF Core. El listado de eventos de consulta usará LINQ y `AsNoTracking()`. Las lecturas de control de los flujos de escritura conservan SQL directo y las respuestas se vuelven a consultar tras confirmar.
- Conservar el `UPDLOCK,HOLDLOCK` sobre la reserva de origen, la comprobación por `ClaveOperacion` y `EventoId`, los índices únicos filtrados para pagos aprobados, la segunda lectura del pago bajo el bloqueo y los lotes que actualizan el estado e insertan el evento o reembolso en la misma transacción. El filtro compartido sigue exigiendo entorno de desarrollo y simulación habilitada.
- En el mismo directorio, separar `ComprobantesEndpoints.cs`, `ComprobantesDtos.cs` y `ComprobantesServicio.cs`. Agregar `ComprobanteTributario` al modelo EF Core con su tipo calculado por SQL Server. La consulta GET proyectará la entidad con LINQ sin seguimiento. La emisión conserva el SQL de control, el bloqueo de origen de Pagos y el lote que toma `sp_getapplock` exclusivo con dueño `Transaction` por emisor/serie y asigna el correlativo al insertar. Se conservan los triggers y las restricciones únicas por pago y por emisor/serie/correlativo.
- Verificar compilación de API y MAUI, Swagger/OpenAPI antes y después con las 76 operaciones y las nueve rutas de cobros, SHA-256 de los módulos fuera del alcance, SQL crítico y cobertura de las 29 entidades. Correr dos ciclos completos consecutivos en bases temporales. Comprobar altas con la misma clave, eventos repetidos y aprobaciones simultáneas de intentos distintos del mismo origen, reembolso único, emisión repetida del mismo pago y correlativos consecutivos para pagos distintos de la misma serie. Consultar en SQL Server el estado y los conteos resultantes. Repetir las regresiones de Reservas, Servicios, Direcciones y Negocios, y Cuentas, y verificar la limpieza de las bases temporales.
- El propietario aprobó el plan y pidió comprobar el filtro `SoloSimulacion` con la simulación deshabilitada.

### Grupo 4 cerrado con Pagos y Comprobantes verificados

- Pagos y Comprobantes se separaron en archivos Endpoints, Dtos y Servicio. `Modulos/Cobros/Pagos.cs` mantiene los auxiliares compartidos `Buscar`, `Origen`, `Acceso` y `SoloSimulacion`. Los tres POST de Pagos y el POST de emisión siguen registrando el filtro por ruta. Los GET conservan sus políticas de autorización.
- `Pago`, `EventoPago`, `Reembolso` y `ComprobanteTributario` son entidades EF Core. El GET de eventos y el GET de comprobante usan LINQ con `AsNoTracking()`. Pagos conserva SQL directo para el bloqueo de origen, las claves de idempotencia y las escrituras de pago, evento y reembolso. Comprobantes conserva SQL directo para el bloqueo de origen, la numeración con `sp_getapplock` y la inserción en la misma transacción.
- Se contrastaron las 29 clases y los 29 mapeos de `ReservasDb` con las 29 tablas `dbo` consultadas en `sys.tables` en ambas bases temporales. La API tiene 18 módulos funcionales y Salud como infraestructura.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. El documento coincide al normalizar el puerto local, con 76 operaciones y nueve rutas de Cobros con Bearer. Se conservaron el SHA-256 de los 52 archivos de módulos fuera de Cobros, ocho bloques de SQL de Pagos, tres de Comprobantes y las cuatro transacciones.
- `Probar-CicloCompleto.ps1` pasó 31 grupos en cada una de dos corridas consecutivas. Las pruebas comprobaron alta idempotente por `ClaveOperacion`, notificaciones repetidas por `EventoId`, una sola aprobación por origen, un reembolso único, un comprobante por pago y correlativos consecutivos 1 y 2 para dos pagos del mismo emisor y serie. Los conteos y estados se verificaron en SQL Server.
- En ambas corridas se reinició la API con `Simulacion:Habilitada=false`. Los cuatro POST devolvieron HTTP 403 con «La simulación local está deshabilitada.». Los cinco GET devolvieron 200 y se conservaron los conteos de las cuatro tablas de Cobros.
- `Probar-Reservas.ps1` pasó dos veces consecutivas. Servicios pasó 21 grupos, Direcciones y Negocios 13, y Cuentas 19. Se verificó la eliminación de todas las bases efímeras de esta entrega. En una corrida de diagnóstico, SQL Server devolvió 1205 en el flujo de última unidad, que el manejador existente convirtió en 409. Se comprobó por separado el mensaje de stock agotado sin competencia y se mantuvo intacto el código de Pedidos.
- Diff, capturas, comparación de tablas y registros completos en `artifacts/reestructuracion-grupo4-cobros/`.

### Migración 007 para proteger el hash de Cuenta

- El propietario aprobó `007_cuenta_hash_no_vacio.sql` con `CHECK (LEN(ContrasenaHash) > 0)` en `dbo.Cuenta`. Es transaccional, valida los datos previos y conserva las filas si detecta un hash incompatible. Los 97 archivos de código y configuración de la API y `001_baseline.sql` conservaron su SHA-256.
- `Preparar-Demo.ps1` y `Actualizar-Base.ps1` aplican 007 después de 005. En una base temporal con 005 se comprobó el rechazo 51005 con un hash vacío preexistente, el respaldo previo con `COPY_ONLY` y `CHECKSUM` verificado por `RESTORE VERIFYONLY`, la reaplicación idempotente y la revalidación de una restricción deshabilitada. La comprobación final devolvió `is_disabled=0` e `is_not_trusted=0`.
- `Probar-Cuentas.ps1` pasó 20 grupos, incluidos registro y login. El `INSERT` vacío y el `UPDATE` a espacios devolvieron 547 de `CK_Cuenta_ContrasenaHash_NoVacio`. Se comprobó que el registro inválido no se insertó y que el hash anterior se conservó byte por byte. Se eliminaron las dos bases temporales y el respaldo de prueba.
- API y MAUI compilaron con 0 errores y 0 advertencias. Swagger y OpenAPI devolvieron 200 antes y después. Los documentos coinciden después de normalizar el puerto local y conservan las 76 operaciones.
- Evidencia de la verificación en bases temporales en `artifacts/migracion-007-cuenta-hash/`. El propietario aprobó aplicar 007 en la base principal.

### Cierre de la API en la base principal y OpenAPI

- 007 se aplicó en `ConectaServicios_Demo` mediante `Actualizar-Base.ps1`. El respaldo `ConectaServicios_Demo_pre007_20261128_155045_207.bak` se creó con `COPY_ONLY` y `CHECKSUM` y se verificó con `RESTORE VERIFYONLY`. La restricción quedó con `is_disabled=0` e `is_not_trusted=0` y hay cero hashes vacíos.
- La marca `ConectaServicios.SeedPresentacion.v1` conservó el valor 1 y las 29 tablas `dbo` conservaron el número de filas y el SHA-256 de sus datos ordenados por clave primaria. Se conservaron también los SHA-256 de 001 y del archivo del seed 006.
- `POST /api/reservas-productos` ahora documenta `201 Created`. Tras normalizar el puerto local, las otras 75 operaciones y el resto de OpenAPI coinciden. API y MAUI compilaron con 0 errores y 0 advertencias, y `Probar-CicloCompleto.ps1` pasó 31 grupos en una base temporal.
- `README.md` ahora documenta la estructura por módulos, las 29 entidades centralizadas y el estado de la base principal. `AGENTS.md` ya describe la continuidad del proyecto y conserva su SHA-256.
- Evidencia en `artifacts/cierre-api-007-openapi/`.
- El propietario confirmó el cierre de la API. Los cambios en `ConectaServicios.Api` quedan en pausa hasta nueva indicación.

### Cliente MAUI, primer flujo aprobado

- Prioridad de demostración: producto de punta a punta, seguido del camino de servicio. El orden acordado de entregas es catálogo de productos, registro desde el catálogo, pedido y reserva, pago simulado, comprobante y panel del prestador. Mostrar el resultado de cada paso antes de continuar.
- La reserva de servicio requiere confirmación del prestador antes del pago. El pedido de producto puede pasar a pago sin esa confirmación. En ambos caminos el prestador titular emite el comprobante y el cliente lo consulta. Para la validación intermedia de producto, el paso de emisión puede ejercerse con la cuenta prestadora en Swagger hasta que se incorpore el panel.
- La demostración de servicio usará dos cuentas. Tras el inicio de sesión, el cliente consultará `GET /api/cuenta`; la propiedad `esPrestador` habilitará un acceso visible al panel del prestador. Usar ViewModels en Confirmar pedido, Pago y Panel del prestador. Las tres pantallas actuales conservan su organización.
- El propietario aprobó el plan del paso 1 y pidió probar el acceso a Mis reservas sin sesión y el cambio de catálogo con una respuesta artificialmente tardía.

### Cliente MAUI, paso 1 de catálogo público verificado

- `HomePage.cs` reúne Servicios, Productos y Mis reservas en una misma lista con plantillas separadas. Los dos catálogos conservan su búsqueda y página de forma independiente. `ApiClient.cs` consume `GET /api/productos?buscar={texto}&pagina={pagina}` sin token. Las tarjetas muestran nombre, descripción cuando existe, precio y disponibilidad.
- La compilación de la solución dio 0 errores y 0 advertencias. En MAUI para Windows se comprobaron búsqueda con resultado y sin coincidencias, stock positivo, agotado y sin control, dos páginas con 23 productos y navegación a Horarios. En dos ejecuciones, Mis reservas sin sesión abrió «Ingresar a mi cuenta». En la compilación final, cancelar el acceso devolvió a Productos con la búsqueda y el resultado intactos.
- Un proxy temporal retuvo 6 segundos la respuesta HTTP 200 de una búsqueda de Productos. Servicios cargó durante la espera y la conexión anterior se cerró al intentar entregar la respuesta tardía. La pantalla conservó Servicios. Se eliminó el proxy y se repitió la comprobación de catálogo y acceso contra la API directa. Se eliminaron las dos bases temporales.
- Evidencia en `artifacts/app-paso1-productos/`. Los cambios de código se limitan a `HomePage.cs` y `ApiClient.cs`. El propietario aprobó el paso 1.

### Cliente MAUI, plan de registro desde el catálogo

- Agregar un acceso directo a Crear cuenta desde Servicios y Productos. El registro abre `AccountPage` en modo registro y conserva la vista, búsqueda y página de origen. Consultar el detalle de un producto y los horarios de un servicio sigue siendo público.
- Incorporar un detalle informativo de producto en `HomePage.cs` con acceso contextual a Crear cuenta. El producto seleccionado queda en la operación que abrió el modal para recuperar el mismo detalle. Desde Horarios, el alta se abre encima de la misma `ServicePage`, que conserva el servicio seleccionado.
- El propietario aprobó el paso 2 y pidió contar el detalle de producto como vista nueva y comprobar que cancelar desde Horarios conserva la posición de la lista con la sesión cerrada.

### Cliente MAUI, paso 2 de registro contextual verificado

- `HomePage.cs` y `ServicePage.cs` abren `AccountPage.cs` directamente en modo registro. Desde la lista se conserva la búsqueda y la página. Desde Horarios se vuelve a la misma agenda. Desde el detalle se recupera el producto seleccionado. El modal de cuenta completa el retorno al terminar de cerrarse.
- El inventario suma **una vista nueva en el paso 2**, el detalle modal «Ver producto». Las tres páginas existentes se reutilizaron. El paso 1 añadió la sección del catálogo de Productos en Inicio.
- MAUI para Windows compiló con 0 errores y 0 advertencias. Se verificaron tres altas HTTP 200 y tres perfiles de cliente en una base temporal. Los recorridos volvieron a Consulta de fisioterapia, al detalle de Kit MAUI 22 y a Productos con el filtro «Kit MAUI» en la página 2 de 2. Una consulta de Mis reservas devolvió 200 con la sesión recién creada.
- Al cancelar desde Horarios, la sesión siguió cerrada. Consulta de fisioterapia conservó la secuencia accesible de turnos y la posición visible, con el primer turno completo del 1 de diciembre a las 09:30 en el mismo punto. La traza registró una única consulta de agenda. También se comprobó que cancelar desde un producto restaura su detalle.
- Evidencia en `artifacts/app-paso2-registro/`. La base temporal quedó eliminada. El propietario aprobó el paso 2.

### Cliente MAUI, paso 3 de reserva y pedido verificado

- El propietario aprobó el paso 3 y pidió bloquear ambos botones de cantidad durante el envío y el reintento. También pidió mensajes neutros mientras la app todavía no consulta pagos.
- Se añadió una pantalla, «Confirmar pedido», y su ViewModel para cantidad, total estimado y envío de una sola línea del negocio seleccionado. Se captura el pedido antes del primer envío y se repiten los mismos datos y la misma `ClaveOperacion` si el resultado es incierto. Inicio incorpora «Mis pedidos» como sección autenticada con número, fecha, estado y total. El detalle «Ver producto» sigue contado como vista del paso 2.
- En MAUI para Windows, la prueba con tres unidades disponibles comenzó con dos unidades seleccionadas y ambos controles habilitados. «Confirmando pedido…» y «Recuperando el pedido con la misma clave…» mostraron los controles de cantidad y confirmación deshabilitados. Un proxy temporal retuvo 12 segundos la respuesta del alta HTTP 201 y entregó 502 al cliente. La API devolvió 200 para el reintento con la misma clave, negocio, producto y cantidad 2. El proxy retuvo esa segunda respuesta 14 segundos para inspeccionar la interfaz. SQL Server verificó un pedido para la clave, total S/ 30.50 y stock final 1 tras un único descuento. «Mis pedidos» mostró el mismo número y total.
- «Mis pedidos» sin sesión abrió el acceso y la primera consulta privada ocurrió después del inicio de sesión. Al agotarse otro producto con la confirmación abierta, la API devolvió 409. La app mostró el error y el catálogo indicó «Agotado» al volver. SQL Server confirmó que no se creó el pedido rechazado.
- La reserva de servicio creada desde Horarios apareció como PENDIENTE con «Esperando confirmación del prestador». El prestador temporal la confirmó por la API y «Actualizar» en Mis reservas mostró CONFIRMADA con «Lista para continuar». El pedido RESERVADA mostró «Listo para continuar».
- La solución compiló con 0 errores y 0 advertencias. `Probar-CicloCompleto.ps1` pasó 31 grupos y comprobó las 76 operaciones en OpenAPI. `Probar-Reservas.ps1` comprobó 201/409 y consulta privada. Conservaron su SHA-256 105 de 109 archivos de código y configuración existentes, incluidos los 97 de la API. Los otros cuatro cambios y los dos archivos añadidos corresponden a MAUI.
- Evidencia en `artifacts/app-paso3-pedidos/`. Se retiró el proxy y SQL Server confirmó la eliminación de las tres bases de prueba. Pendiente presentar el paso 3 al propietario y esperar su aprobación antes de implementar el paso 4, pago simulado.

### Integración del aporte de empleados y bienvenida

- El propietario aprobó incorporar el aporte de su compañero. Se añadió el módulo de empleados por negocio, con roles de recepción, pedidos y encargado, revocación por el titular y auditoría. `Validaciones/` reúne las comprobaciones extraídas de los servicios. La autorización delegada de Agenda, Reservas y Pedidos se consulta dentro de las transacciones de escritura. Pagos y Comprobantes conservan su código.
- `EmpleadoNegocio` e `HistorialEmpleadoNegocio` son entidades EF Core en `Datos/Entidades/`. La migración aditiva 008 exige 005 y el CHECK validado de 007. El actualizador comprueba la marca y las dos tablas al terminar. La documentación de rutas y roles está en [Empleados por negocio](Entregas/Empleados-Negocio.md).
- `ConectaServicios_Demo` en `.\SQLEXPRESS` quedó en esquema 008. Antes de actualizar se verificó `ConectaServicios_Demo_pre008_20261129_170938_927.bak` con `RESTORE VERIFYONLY` y `CHECKSUM`. Las 29 tablas previas conservaron conteos y SHA-256. Se verificaron la marca del seed 006, la restricción 007 y las claves foráneas nuevas. Las dos tablas de empleados quedaron vacías. La configuración habitual devolvió HTTP 200 en salud y en ambos catálogos.
- La nueva `WelcomePage` ofrece Ingresar, Crear cuenta y Explorar catálogo. El encabezado de Inicio acomoda sus controles en dos filas en la ventana compacta. MAUI para Windows mostró Servicios y Productos sin sesión. Sobre una base temporal se verificaron la cancelación del acceso, registro, cierre de sesión, protección de Mis pedidos e ingreso con la cuenta creada.
- Compilación con 0 errores y 0 advertencias. Swagger devolvió 200 y OpenAPI conserva las 76 operaciones anteriores, con siete nuevas protegidas por Bearer. `Probar-CicloCompleto.ps1 -Empleados` pasó 43 grupos en cada una de dos corridas. También pasaron Cuentas (20), Direcciones y Negocios (13), Servicios (21) y Reservas (201/409 y privacidad). Se verificó la eliminación de las siete bases temporales.
- Evidencia en `artifacts/integracion-companero/`. El siguiente paso del flujo MAUI es diseñar el pago simulado, primero desde Mis pedidos. La gestión de empleados en MAUI queda pendiente del panel del prestador.

### Verificación de concurrencia tras la delegación por negocio

- El diff de los tres servicios se comparó con las copias inmediatamente anteriores a la integración. Agenda conserva los siete bloques SQL del servicio e incorpora el bloqueo del negocio por ID seguido de la comprobación del rol. Reservas agrega `NegocioId` a la lectura bajo `UPDLOCK,HOLDLOCK` y verifica el rol antes de comparar la versión. Se conservan la conexión, el lote de `SESSION_CONTEXT` y su limpieza. Pedidos conserva los diez bloques SQL en su orden original y consulta el permiso al cambiar el estado dentro de la transacción existente.
- Dos corridas consecutivas de `Probar-Reservas.ps1` devolvieron 201 y 409 para un turno compartido y verificaron la privacidad. Dos corridas consecutivas de `Probar-CicloCompleto.ps1 -Empleados` pasaron 43 grupos cada una. La última unidad devolvió 201 y 409, con stock 0 y una fila de pedido, detalle e historial. Las dos generaciones simultáneas del titular devolvieron 200 y 200 con 0 y 6 turnos creados. Cada ciclo comprobó además la generación y confirmación por recepción, la versión concurrente de Reservas y la repetición de `ClaveOperacion` en Pedidos.
- Diffs y registros en `artifacts/verificacion-concurrencia-delegada/`. Se comprobó la eliminación de las cuatro bases temporales. El paso 4 de MAUI sigue pendiente.
- El propietario aprobó los permisos delegados de Agenda, Reservas y Pedidos.
- El propietario aprobó individualmente `WelcomePage.cs` como pantalla nueva de entrada. La [guía de demostración](Entregas/Sprints-04-10-Entrega.md#navegación-en-vivo-en-maui) documenta que reingresar desde la bienvenida reinicia el catálogo. Se acepta ese comportamiento para esta entrega.

### Cliente MAUI, paso 4 de pago simulado verificado

- El propietario aprobó el plan y pidió una prueba con dos sesiones y un aviso de simulación visible durante todo el recorrido. `PagoPage.cs` y `PagoViewModel.cs` se reutilizan desde Mis pedidos y Mis reservas. El aviso fijo «SIMULACIÓN LOCAL» y «Sin dinero real» queda encima del área desplazable. Las tarjetas consultan el pago existente y ofrecen Pagar, Continuar pago, Ver pago o Nuevo intento según corresponda.
- El cliente consulta `GET /api/pagos` y `GET /api/pagos/{id}`, crea el intento con `POST /api/pagos` y simula su resultado con `POST /api/pagos/{id}/simular`. Mientras el pago está pendiente y la pantalla es visible, consulta el detalle cada dos segundos. Los resultados aprobado y rechazado aparecen en la misma pantalla y la tarjeta se actualiza al volver.
- En MAUI para Windows se dejó abierto el pago pendiente del cliente. El titular entró con sus propias credenciales y aprobó ese mismo pago por HTTP. El sondeo del cliente recibió APROBADO 1,314 segundos después y la pantalla lo mostró sin interacción. En un caso separado, el titular ganó la carrera y la solicitud del cliente devolvió 409. La consulta inmediata recuperó APROBADO y la pantalla mostró ese resultado.
- Se verificaron la recuperación de un pendiente, el rechazo seguido de un intento nuevo, la reapertura de un pago aprobado, el paso de una reserva pendiente a confirmada y pagable, y el mensaje de la API al deshabilitar la simulación con 403. Un proxy temporal descartó las respuestas del alta y de la simulación. El cliente reenvió la misma `ClaveOperacion` y el mismo `EventoId` con su resultado. Las respuestas idempotentes recuperaron el mismo pago.
- La solución compiló con 0 errores y 0 advertencias. El SHA-256 de los 113 archivos de la API coincidió y OpenAPI conservó las 83 operaciones. Dos corridas de `Probar-CicloCompleto.ps1 -Empleados` pasaron 43 grupos cada una. Se verificó la eliminación de las cuatro bases de prueba. Evidencia en `artifacts/app-paso4-pago/`.
- El propietario aprobó el paso 4 tras verificar la aprobación desde otra sesión y el 409.

### Cliente MAUI, paso 5 de comprobante y panel verificado

- El propietario aprobó implementar la consulta, el panel y la emisión. Pidió repetir el recorrido completo de una reserva con Recepcionista y que la ayuda de formato del formulario dejara la validación de emisión a la API.
- `ComprobantePage.cs` se abre desde el pago aprobado. Consulta `GET /api/pagos/{id}/comprobante`, con el ID del pago. Ante 404, muestra «Pendiente de emisión por el prestador» y ofrece Actualizar. Al emitirse, muestra serie, correlativo, emisor, receptor, fecha y monto. El aviso «SIMULACIÓN LOCAL — SIN VALIDEZ TRIBUTARIA» permanece visible.
- `PanelPrestadorPage.cs` y `PanelPrestadorViewModel.cs` muestran los negocios del titular y las colaboraciones vigentes. Inicio ofrece Panel del prestador según `GET /api/cuenta` y `GET /api/cuenta/negocios-colaborador`. El negocio seleccionado determina las vistas disponibles. Titular, Recepcionista y Encargado pueden confirmar reservas con la `Version` recibida. Titular, Pedidos y Encargado pueden consultar pedidos. El titular puede emitir comprobantes de pagos de su negocio.
- `EmitirComprobantePage.cs` y `EmitirComprobanteViewModel.cs` envían `POST /api/pagos/{id}/comprobante` para una boleta o factura. Windows MAUI mostró los rechazos reales de la API al enviar una factura con DNI (400) y una factura con receptor válido cuando el titular aún no tenía RUC (409). Ante un 409 o una respuesta incierta, la app consulta si ya existe el comprobante. Para ambas boletas el proxy temporal entregó 502 después de que la API guardó el comprobante con 201. La app recuperó cada comprobante existente con GET 200.
- Recorridos completos en Windows MAUI sobre una base temporal. El pedido terminó en la factura `F001-000001`. La reserva confirmada por el titular terminó en la boleta `B001-000001` y la confirmada por Recepcionista en `B001-000002`. En las dos reservas pagó el cliente, emitió el titular y consultó el cliente. SQL Server confirmó un comprobante simulado por pago y la cuenta correcta en cada historial de confirmación. La emisión solicitada por Recepcionista devolvió 403. La repetición idéntica por el titular recuperó el mismo comprobante con 200.
- Compilación de la solución con 0 errores y 0 advertencias. OpenAPI conservó las 83 operaciones y los 113 archivos de la API conservaron su SHA-256. Dos corridas consecutivas de `Probar-CicloCompleto.ps1 -Empleados` pasaron 43 grupos cada una. Dos corridas consecutivas de `Probar-Reservas.ps1` verificaron 201/409 por turno compartido y consulta privada. Se retiró el proxy temporal y se confirmó la eliminación de las cinco bases de prueba. Evidencia en `artifacts/app-paso5-comprobante/`.

### Trabajo pendiente de Direcciones antes de la exposición

- La separación en `DireccionesEndpoints.cs`, `DireccionesDtos.cs` y `DireccionesServicio.cs` quedó completada en la Ronda 1. El caso del 409 ya pasó por HTTP en `artifacts/reestructuracion-grupo3-ronda1/probar-ciclocompleto.log`. Queda pendiente el recorrido manual en Swagger para la exposición.
- [ ] Probar manualmente en Swagger, sobre una base temporal, la eliminación de una dirección vinculada a una reserva a domicilio. Con la sesión del cliente titular, crear una dirección propia, marcarla como predeterminada y usar su `direccionId` al reservar un turno a domicilio. Ejecutar `DELETE /api/cuenta/direcciones/{id}` y comprobar HTTP 409 con el detalle «La dirección está marcada como predeterminada o se usa en una reserva.». Volver a consultar las direcciones y la reserva para confirmar que la dirección, su marca de predeterminada y el vínculo con la reserva se conservaron.

### Reglas para la demo, paso 1 de compra en negocios vinculados

- El alta de pedidos y reservas verifica al titular y a cualquier empleado activo dentro de la transacción existente. El rechazo devuelve 403 antes de rebajar stock u ocupar el turno. Las consultas públicas con sesión excluyen esos negocios antes del conteo y la paginación. Los detalles asociados devuelven 404 para la cuenta vinculada.
- MAUI adjunta la sesión activa a las consultas de compra y reinicia la paginación al cambiar de cuenta. La App compiló en Windows y Android. Queda pendiente verificar visualmente esa recarga.
- La matriz HTTP comprobó invitado, titular, empleado activo, cliente ajeno, empleado revocado y reactivación. SQL confirmó que los rechazos dejaron intactos el stock y las reservas. Dos altas permitidas descontaron dos unidades, con reintento 200 y 409 si cambia la cantidad. `Probar-Reservas.ps1` verificó el turno compartido 201/409. El ciclo completo con `-Empleados -Mapa` verificó la última unidad 201/409 y conservó 88 operaciones OpenAPI. Los registros están en `artifacts/reglas-paso1/`.

### Reglas para la demo, paso 2 de pago con tarjeta de prueba

- MAUI inicia pagos con el método `TARJETA` y muestra un campo con los dos números de prueba, el aviso permanente de simulación y el resultado de la API. La pantalla conserva la consulta automática y el reintento del mismo evento. La entrada se utiliza temporalmente para el envío y el reintento.
- Solo el comprador de la reserva o el pedido puede procesar el pago. El servidor calcula el resultado a partir de `numeroTarjeta`; el cuerpo anterior con `resultado` y un número de prueba desconocido devuelven 400 sin crear eventos. Los bloqueos, las claves de idempotencia, los índices y el flujo de emisión y consulta de comprobantes se conservaron.
- Solución compilada para API y MAUI Windows y Android con 0 errores y 0 advertencias. Dos corridas consecutivas de `Probar-CicloCompleto.ps1 -Empleados -Mapa` pasaron 57 grupos y conservaron 88 operaciones OpenAPI. Confirmaron los casos de autenticación, las dos tarjetas, reintentos, carreras de pago, emisión y consulta, y los 403 con la simulación apagada. La pantalla se revisó en código y compilación. Evidencia en `artifacts/reglas-paso2/`.

### Reglas para la demo, paso 3 de catálogo de agua

- `013_demo_agua.sql` requiere la base de demo, el seed 006 y las coordenadas de 012 para las dos sedes de prueba. Se aplica explícitamente con `sqlcmd` después de preparar esos datos. Reutiliza a la profesional y el horario vigente de Bienestar del Amazonas para el servicio. La repetición conserva el stock existente.
- Punto de prueba en Iquitos de latitud `-3.749322` y longitud `-73.244409`. Agua sin gas 500 ml queda a 75,41 m y Agua mineral 1 L a 195,63 m de las sedes principales. HTTP devolvió solo el primer producto a 100 m y ambos desde 500 m. El servicio apareció en los cuatro radios y presentó turnos elegibles en la base temporal.
- En la base temporal se insertaron una categoría, dos productos, un servicio y una asignación. La segunda corrida insertó cero filas. Se aplicó 013 en `ConectaServicios_Demo` tras verificar `ConectaServicios_Demo_pre013_20261130_202343_866.bak` con `COPY_ONLY`, `CHECKSUM` y `RESTORE VERIFYONLY`. Se conservaron los conteos previos de direcciones, cuentas, imágenes, reservas y pedidos. La solución compiló con 0 errores y 0 advertencias. Evidencia en `artifacts/reglas-paso3/`.

### Mapa de negocios, paso 1 de base y logos

- El propietario aprobó el mapa por sede con fichas nativas, negocios vinculados de consulta, búsqueda de Inicio ordenada por cercanía y radio optativo. El prototipo anterior quedó resguardado en `artifacts/mapa-borrador-anterior/` fuera del repositorio.
- `014_imagen_negocio.sql` amplía `CK_Imagen_Tipo` y se ejecuta desde Preparar-Demo y Actualizar-Base. `015_logos_demo.sql` es opcional y se aplica por separado con `sqlcmd -S .\SQLEXPRESS -E -C -b -f 65001 -d ConectaServicios_Demo -i database/015_logos_demo.sql`. Inserta logos PNG distintos para los negocios de los seeds presentes y conserva los logos existentes.
- En una base temporal, 015 insertó cuatro logos y la segunda corrida insertó cero. SQL rechazó un tipo inválido con 547 y un segundo logo del mismo negocio con 2627. Se verificó la eliminación de la base temporal.
- La Demo recibió 014 y 015 tras verificar `ConectaServicios_Demo_pre014_20261130_224857_354.bak` con `COPY_ONLY`, `CHECKSUM` y `RESTORE VERIFYONLY`. El CHECK quedó habilitado y validado. Los SHA-256 de las 15 imágenes anteriores se conservaron. La solución compiló con 0 errores y 0 advertencias. Evidencia en `artifacts/mapa-negocios-paso1/`.

### Mapa de negocios, paso 2 de API

- `GET /api/catalogo/mapa/sedes` devuelve hasta 100 sedes de la zona visible y `hayMas`. El detalle devuelve oferta paginada, categorías, distancia y URL de logo. El vínculo de titular o empleado activo se incluye en ambos resultados. El catálogo comercial de servicios y productos ordena por la sede elegible más próxima antes de paginar cuando recibe coordenadas.
- Solo el titular modifica el logo. El GET es público para un negocio activo de una cuenta activa. El 403 de compras en negocios vinculados y las rutas anteriores de mapa por ítem y recojo conservan su comportamiento.
- Pruebas HTTP en base temporal con invitado, titular, empleado activo, empleado revocado y cliente ajeno. Se verificaron precios y dos páginas de oferta, `agua` a 100 y 500 m, orden de catálogo antes de paginar, 100 pines únicos de 117 sedes, 403 en compra/reserva y SHA-256 del logo cargado por el titular. La regresión completa pasó los 57 grupos y OpenAPI publicó 90 operaciones. La solución compiló con 0 errores y 0 advertencias. Evidencia en `artifacts/mapa-negocios-paso2/`.

### Mapa de negocios, paso 3 de MAUI

- Inicio muestra la lista de compra ordenada por el servidor cuando hay ubicación. El botón Mapa abre el mapa de sedes con el texto vigente y empieza sin radio. Leaflet 1.9.4 y sus recursos viajan con MAUI. El toque de un pin se intercepta localmente para abrir una ficha nativa con logo, oferta, dirección, distancia y acceso a Ver negocio.
- Windows y Pixel 7 abrieron el mapa sin ubicación, mostraron la ficha tras el toque y completaron Ver negocio. El Pixel pidió el permiso real y recibió el GPS simulado de Iquitos. El WebView del mapa usa una capa de software solo en Android para evitar el `SIGSEGV` de `libhwui` que se reprodujo al abrir Ver negocio, incluso al cambiar el renderizador del emulador.
- Con el texto «agua» precargado únicamente en copias de prueba, Buscar mantuvo Inicio y mostró el servicio a 75 m. El botón Mapa mostró cuatro sedes con coincidencias y siete al quitar el filtro. Windows simuló el GPS en la copia de prueba y Android usó el GPS del emulador. La prueba de escritura normal en el Pixel reprodujo el pendiente de Buscar y confirmó `ObjectDisposedException` en `CancellationTokenSource.Cancel()` dentro de `HomePage.SearchAsync`. La corrección de Buscar quedó fuera del cambio.
- La solución final compiló con 0 errores y 0 advertencias en API, MAUI Windows y MAUI Android. Las capturas, los resultados de la interfaz y los registros quedaron en `artifacts/mapa-negocios-paso3/`.

### Bloqueantes de la demo, paso 1 de Buscar

- Las búsquedas vacías ya no crean un `CancellationTokenSource` de sugerencias. Las búsquedas con texto limpian la referencia antes de desechar su solicitud, incluso al cancelarla o si falla la consulta.
- Se escribió «agua» en el campo vacío de las compilaciones reales y se activó Buscar. Windows mostró dos productos de agua y el Pixel 7 mostró Entrega programada de agua. Ambos conservaron Inicio con el botón Mapa. En el Pixel se usó el teclado para acceder a los controles de búsqueda por la superposición pendiente.
- API, Windows y Android compilaron con 0 errores y 0 advertencias. Capturas y registros en `artifacts/bloqueantes/01-buscar/`.

### Bloqueantes de la demo, paso 2 de Ver pedidos

- La confirmación vuelve a la misma instancia de Inicio, selecciona Pedidos y conserva el carrito compartido por Inicio y el detalle del producto. Solo se elimina el grupo que confirmó la API.
- En el Pixel 7 se agregaron dos productos de dos negocios desde los resultados de «agua» y se abrió el carrito desde el segundo detalle. Tras confirmar recojo de un grupo y pulsar Ver pedidos, apareció el pedido #4, con pago disponible. Volver a Carrito mostró únicamente Agua mineral 1 L del negocio restante. Prueba en SQL temporal, con capturas en `artifacts/bloqueantes/02-pedidos/`.
- La solución compiló con 0 errores y 0 advertencias. La ejecución visual de Windows quedó pendiente porque Control de aplicaciones bloqueó el ejecutable local al iniciarlo (evento 3077 de Code Integrity).

### Bloqueantes de la demo, paso 3 de gestión

- El avatar ofrece «Mi cuenta» para la sesión y «Mi cuenta y gestión» para abrir el menú ampliado. Desde «Mi cuenta» también se puede abrir gestión. Direcciones se ofrece dentro del menú según `EsCliente`; se retiró el acceso directo que se mostraba a cualquier cuenta autenticada.
- En el Pixel 7, el menú de la titular mostró Perfil, Mis direcciones y Mis negocios. En el negocio se vieron Sedes, Servicios, Productos, Profesionales, Equipo y Agenda. La administradora con `EsCliente=false` vio Administración y abrió Categorías y Administradores. Sus opciones no incluyeron Mis direcciones. Capturas en `artifacts/bloqueantes/03-gestion/`.
- La solución compiló con 0 errores y 0 advertencias. Windows volvió a bloquear el lanzamiento del ejecutable de prueba mediante Control de aplicaciones. Quedó pendiente el recorrido visual de gestión en Windows.

### Bloqueantes de la demo, paso 4 de áreas seguras en Android

- La raíz de `MainActivity` aplica los márgenes que Android comunica para barras del sistema, recortes y teclado. El ajuste es nativo de Android. Los archivos de Windows y los diseños compartidos quedaron intactos en este paso.
- Pixel 7 API 36, verificado por toque directo. Avatar, buscador, Servicios y Productos quedaron bajo la barra superior y la navegación inferior por encima de los gestos del sistema. Se abrió Carrito, se confirmó un pedido por recojo y en Pago quedaron visibles «SIMULACIÓN LOCAL», «Sin dinero real» y el campo de tarjeta con el teclado abierto.
- Se vieron en la ficha de Bienestar del Amazonas las etiquetas «Tu negocio» con Lucía y «Colaboras aquí» con Diego, recepcionista activo en la base temporal. Evidencia en `artifacts/bloqueantes/04-areas/`.
- La solución compiló con 0 errores y 0 advertencias. Windows volvió a bloquear el ejecutable de prueba mediante Control de aplicaciones. Quedó pendiente el recorrido visual de Ver pedidos, gestión, áreas seguras y etiquetas del mapa en Windows. Buscar sí cuenta con verificación y captura en ambos destinos.

### Cierre de exposición, catálogo 011

- Se respaldó `ConectaServicios_Demo` en `.\SQLEXPRESS` con `COPY_ONLY` y `CHECKSUM`. `RESTORE VERIFYONLY WITH CHECKSUM` validó `ConectaServicios_Demo_pre011_20261201_002101_707.bak`.
- En una copia restaurada de la Demo, 011 pasó de 9 a 12 servicios, de 8 a 11 productos y de 5 a 6 categorías. Se repitió sin cambios. Se conservaron los datos de 006, las coordenadas, el catálogo de agua, la restricción de 014 y el contenido de los logos de 015. Se aplicó el mismo script en la Demo y se eliminó la copia temporal. `DBCC CHECKCONSTRAINTS` y el `DBCC CHECKDB` posterior a las fotos terminaron sin errores. Evidencia en `artifacts/cierre-exposicion/01-catalogo/`.

### Cierre de exposición, fotos del catálogo

- `scripts/Cargar-Imagenes-Demo.ps1` carga las 23 fotos de servicios y productos en una base marcada como Demo con 003, 006, 011 y 013 ya cargadas. Busca por nombre de ficha y negocio, valida los JPEG y conserva las imágenes existentes. Para la instancia local se ejecuta `pwsh -File .\scripts\Cargar-Imagenes-Demo.ps1 -Servidor '.\SQLEXPRESS' -Nombre ConectaServicios_Demo`.
- La copia temporal insertó 23 fotos la primera vez y 0 la segunda. La Demo insertó 9, conservó las 14 fotos existentes, los cuatro logos y el avatar, y en la segunda carga insertó 0. Los 23 GET de imágenes devolvieron 200 con `image/jpeg` y SHA-256 idéntico al archivo correspondiente. Los JPEG tienen entre 34 687 y 290 071 bytes. Evidencia en `artifacts/cierre-exposicion/02-fotos/`.

### Cierre de exposición, verificación final

- `dotnet build ConectaServicios.slnx` compiló API, MAUI Windows y MAUI Android con 0 errores y 0 advertencias. `Probar-CicloCompleto.ps1 -Empleados -Mapa` pasó 57 grupos y el documento OpenAPI expuso 90 operaciones. Las suites de Cuentas, Direcciones y Negocios y Servicios pasaron 20, 13 y 21 grupos respectivamente. `Probar-Reservas.ps1` volvió a confirmar 201/409 por un turno compartido. El ciclo completo también confirmó la última unidad de stock, la generación simultánea de turnos y los 403 con la simulación apagada.
- En una base temporal con el catálogo y las fotos finales se registró un cliente y se abrió una sesión separada con Lucía, titular de Bienestar del Amazonas. «Agua» devolvió los dos productos ordenados a 75,4 m y 195,6 m, además del servicio de entrega. La titular recibió 403 tanto al comprar como al reservar en su negocio. Se comprobaron los mismos conteos de stock y de reservas del turno antes y después. El pedido del cliente devolvió 201 y repetir la clave devolvió 200 con el mismo ID y un solo descuento.
- Para el mismo pedido, la tarjeta terminada en 0002 dejó el primer pago rechazado y el comprobante devolvió 409. Con la tarjeta 0001 el segundo pago fue aprobado. Repetir el evento devolvió 200 con un solo evento persistido. La titular emitió la boleta simulada (201), el cliente la consultó (200) y su intento de emitirla obtuvo 403. La base temporal se eliminó. En la Demo principal, la consulta de agenda del servicio de agua devolvió 16 turnos libres al momento del cierre. Registros en `artifacts/cierre-exposicion/04-regresion/`.

#### Pendientes de exposición

- El evento 3077 identifica la política `VerifiedAndReputableDesktop` de Smart App Control. Authenticode devolvió `NotSigned` para el EXE local. El desbloqueo compatible con la protección activa requiere publicar una compilación firmada con un certificado de firma de código de confianza. Queda pendiente repetir el recorrido visual de Windows. [Identificadores de las políticas de Microsoft](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/inbox-appcontrol-policies) y [firma de aplicaciones para Smart App Control](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/code-signing-for-smart-app-control).
- La ficha de producto todavía consulta el mapa antiguo sin coordenadas para resolver el vendedor. Esa consulta devolvió 200 y cero resultados en el recorrido, así que la ficha puede mostrar «Negocio registrado». Los tres servicios añadidos por 011 devolvieron cero turnos. Son fichas de catálogo hasta que se les asignen horarios.
- La revisión de código confirma que el carrito vive en memoria. También queda sin reproducir la posible sustitución del selector por una respuesta tardía al cambiar rápido entre recojo y domicilio. Ambos quedaron fuera del cierre funcional solicitado.

### Android Release a través de ngrok

- Android Release usa por defecto `https://prankster-glimmer-lilly.ngrok-free.dev` vía `ConectaServiciosApiUrl`; Debug conserva `http://10.0.2.2:5143`. El handler envía `ngrok-skip-browser-warning: 1` únicamente al origen HTTPS exacto. Las fotos de las tarjetas, el detalle y la cuenta pasan por ese cliente, al igual que el logo del negocio en la ficha de sede.
- Android Debug y Release compilaron con 0 errores y 0 advertencias. En el Pixel 7, Debug mostró el catálogo local con imágenes. La prueba del handler comprobó que el encabezado queda ausente en la URL del emulador, otros hosts, puertos y HTTP. El APK Debug instalado directamente se compiló con `EmbedAssembliesIntoApk=true` porque el paquete de Fast Deployment no incluía los ensamblados.
- En el APK Release final, la prueba en el Pixel 7 abrió Inicio después del login, mostró el catálogo, cargó la foto del detalle de producto y mostró el logo en la ficha de Iquitos Tacna. El inspector del túnel confirmó 200 para login y catálogo con JSON, para la foto con JPEG y para el logo con PNG, con el encabezado presente. Durante el recorrido hubo fallos intermitentes de conexión. El login final se completó al reintentar. Capturas, registros y el APK probado en `artifacts/ngrok-android/`.

#### Diagnóstico de conexión antes de la exposición

- El mismo APK Release, comprobado por SHA-256, tuvo cinco arranques en frío en el Pixel 7 emulado, con un envío de login en cada uno. Las rondas 3 y 5 completaron login y catálogo con HTTP 200. Las rondas 1, 2 y 4 mostraron el error de conexión de `ApiClient` y el agente local de ngrok carece de una entrada para esos intentos. La excepción interna se pierde cuando `ApiClient` traduce `HttpRequestException`. En cinco arranques adicionales, Productos abrió como invitado cinco veces con HTTP 200.
- Cinco controles de catálogo local y tres de login local devolvieron 200. Cinco controles de catálogo por el túnel desde Windows agotaron el límite de espera de 8 segundos. Con curl, la salud por IPv4 respondió en dos de cinco y falló en tres. Por IPv6, agotó el tiempo de conexión en los cinco intentos. Google y Cloudflare respondieron en los controles por ambas familias. La evidencia apunta al trayecto hacia el túnel. Queda sin aislar el punto exacto del corte. No hubo un código HTTP ni un `ngrok-error-code` que identifique una cuota en los fallos observados.
- La verificación en celular físico y con varios participantes queda pendiente. La sesión anterior conservó capturas y respuestas exitosas, pero carece de un registro completo para contar todos sus fallos. Evidencia de la repetición y reconstrucción de la sesión anterior en `artifacts/ngrok-android/repeticion/`.

### Android Release por el hotspot del teléfono

- El perfil `demo-hotspot` inicia la API en Development y escucha en `0.0.0.0:5143`. Las pruebas usaron la red «Rai 58». `ipconfig` mostró la laptop en `10.96.232.58/24` y la puerta de enlace `10.96.232.229`, que coincide con la interfaz `ap0` del teléfono. Se detuvo el agente ngrok.
- Android Release admite el modo de demo con `-p:ConectaServiciosDemoIp=10.96.232.58 -p:AndroidPackageFormats=apk`. El build genera una excepción HTTP para una sola IPv4 privada y la App exige el puerto 5143. El APK compiló con 0 errores y 0 advertencias. La inspección del APK confirmó el bloqueo general de HTTP y la excepción exacta. El APK se instaló y abrió en el teléfono físico. La automatización de toques por ADB recibió `INJECT_EVENTS`; queda pendiente observar el login y el catálogo dentro de la interfaz del APK.
- Desde el mismo teléfono por `ap0`, salud, login y búsqueda autenticada de «agua» dieron HTTP 200 con datos móviles activos y con datos móviles desactivados. La prueba sin datos confirmó Wi-Fi cliente desactivado y ningún enlace de salida del hotspot. Devolvió Agua sin gas 500 ml y Agua mineral 1 L. Se restauró el ajuste de datos móviles. La prueba fue con modo avión desactivado. Evidencia en `artifacts/demo-hotspot/`.
- La conexión actual seguía como Pública y la comprobación HTTP pasó con las reglas existentes. Se creó y verificó con elevación la regla `ConectaServiciosDemoHotspot5143`, habilitada para TCP 5143 solo en perfil Privado, interfaz Wi-Fi, destino `10.96.232.58` y origen `10.96.232.229`. No se cambió el perfil de la red.
- El despliegue Release de Visual Studio en el Xiaomi instaló paquetes divididos y Android abortó con `Invalid compressed assembly descriptor index 127`. La configuración local de Release para hotspot se ajustó para generar un solo APK ARM64. Se compiló con cero errores y advertencias, se desplegó mediante MSBuild de Visual Studio y se verificaron la coincidencia del SHA-256 del APK instalado y el arranque en frío en el teléfono.

### Compra directa y seguimiento de reservas

- El detalle de producto ofrece «Comprar» y «Agregar al carrito». El modal usa el ViewModel de confirmación y comparte con el carrito la consulta de sedes y direcciones. Exige modalidad y destino. Se simuló una respuesta perdida para comprobar que el reintento conserva la clave, cantidad, modalidad y destino en el mismo cuerpo. La confirmación abre Pago con el total real. «Volver a Mis pedidos» regresa al Inicio existente.
- Horarios lleva a Mis reservas al crear la solicitud. La tarjeta nueva queda primero. Las acciones de pago usan los estados devueltos por la API y la validación del servidor sigue vigente.
- La solución compiló para API, Windows y Android con 0 errores y 0 advertencias en una carpeta aislada. En el Pixel 7 se canceló un modal sin crear pedido, se comprobó el acceso al carrito desde Inicio y se completaron dos compras directas que abrieron Pago. Recojo con dos unidades por S/ 36.00 y domicilio con una unidad por S/ 18.00. Se comprobó por HTTP el modo, el destino, la cantidad y el total de ambos pedidos.
- En el mismo Pixel 7, la reserva pendiente apareció primero en Mis reservas con «Esperando confirmación del prestador» y sin botón Pagar en la tarjeta. Un intento por HTTP recibió 409. La titular confirmó la reserva mediante su propia sesión. Al pulsar Actualizar apareció Pagar y se abrió Pago simulado. API y App usaron una base temporal. El recorrido visual se realizó en Android.
- La tercera regresión completó 57 grupos y OpenAPI expuso 90 operaciones. Las dos primeras se detuvieron en el reenvío concurrente de un pedido con la misma clave y un 409 inesperado. En el log de una de ellas, SQL Server registró un interbloqueo 1205. Queda abierto ese caso de la API. Evidencia en `artifacts/compra-directa/`.

### Referencia visual de Mercado Libre aplicada al cliente — 1 de diciembre de 2026

- El propietario aportó un video de 26 segundos como referencia de estructura y movimiento. Se observó un catálogo de dos columnas con fotos, búsqueda y categorías permanentes; detalle con imagen grande, información en secciones y acción de compra visible; cabecera compacta al desplazarse; y regreso a la posición del catálogo. No se observó una transición animada compleja que justificara reproducirla.
- El catálogo MAUI ahora usa dos columnas, fotografías de 138 px y tarjetas compactas con categoría, nombre, una línea de contexto, precio, disponibilidad o duración y acción. Conserva la búsqueda y el selector de Servicios/Productos en la cabecera existente. Se empleó turquesa `#08776F` en datos y acciones secundarias, con coral para la acción principal. No se añadieron descuentos ni otros datos ajenos a la API.
- El detalle de producto muestra la imagen principal a 310 px, un regreso superpuesto y una cabecera con título cuando se desplaza más de 220 px. Mantiene la barra fija de Comprar/Agregar al carrito y las secciones de negocio, descripción y productos relacionados; la sección de relacionados se oculta cuando está vacía. El detalle de servicio muestra su foto y datos esenciales antes de los turnos.
- Inicio conserva el `CollectionView` al volver de un detalle de producto o servicio, en vez de vaciarlo y solicitarlo otra vez. Así mantiene la posición, consulta, página y selección de catálogo. Una nueva búsqueda, cambio de vista, sesión o actualización explícita sigue recargando los datos.
- Verificación: `dotnet build` MAUI Windows y Android `android-arm64` terminaron con 0 errores y 0 advertencias; `git diff --check` no encontró problemas. Pendiente recorrer visualmente ambas plataformas y comprobar toque, desplazamiento, regreso y contenido con fotografías reales antes de considerar cerrada esta ampliación visual.

### Corrección de ruta intermedia Android — 1 de diciembre de 2026

- Visual Studio informó `DirectoryNotFoundException` al generar `MauiRecyclerView_3_ParentScrollGestureDispatcher_DescendantDisallowInterceptListener.java` en `src/ConectaServicios.App/obj/Debug/net10.0-android/...`. La ruta absoluta original tenía 265 caracteres. Se añadió `src/ConectaServicios.App/Directory.Build.props` para generar los intermedios en `obj/app/` de la raíz del repositorio y excluir el `obj` anterior del proyecto de la inclusión automática de fuentes.
- El archivo Java problemático se generó en la nueva ubicación con una ruta de 258 caracteres. Compilaron Windows, Android `android-arm64` y Android `android-x64` con cero errores y advertencias. Queda pendiente confirmar el botón de inicio de Visual Studio en el equipo del propietario; la compilación Android sin `RuntimeIdentifier` explícito aún termina con un fallo de MSBuild sin diagnóstico, distinto de la excepción de ruta reportada.

### Inicio desde Visual Studio y visibilidad del rediseño — 1 de diciembre de 2026

- El propietario señaló que la interfaz en Visual Studio seguía igual. Se confirmó que `ConectaServicios.slnLaunch` inicia `ConectaServicios.App.csproj` con `Windows Machine` y que Visual Studio apunta al mismo repositorio. La pantalla de Bienvenida no había cambiado en la primera adaptación del catálogo, por lo que al arrancar no mostraba una diferencia visible. Se rediseñó Bienvenida con una presentación luminosa y se añadió un bloque de descubrimiento a Inicio, además de las tarjetas y detalles ya ajustados.
- Se intentó resolver un bloqueo del ejecutable mediante una salida alternativa, pero no correspondía al flujo pedido. Se retiró `BaseOutputPath`; el proyecto vuelve a producir `src/ConectaServicios.App/bin/Debug/net10.0-windows10.0.19041.0/win-x64/ConectaServicios.App.dll`, la salida normal de Visual Studio. Esa compilación terminó con cero errores y advertencias después de retirar la salida alternativa.
- Pendiente: detener cualquier sesión anterior, iniciar de nuevo el perfil «ConectaServicios completo» desde Visual Studio y comprobar visualmente Bienvenida, dos columnas en el catálogo y detalle. No se cuenta como verificación visual la compilación ni el intento fallido de inspección de la ventana.

### Corrección tras capturas del propietario — 1 de diciembre de 2026

- El propietario rechazó el bloque grande de presentación en Bienvenida y la franja «Descubre negocios de Iquitos» en Inicio. Se retiraron ambos. Bienvenida conserva logo, título, subtítulo y accesos a catálogo, ingreso y registro.
- Las capturas mostraron el catálogo todavía en una sola columna pese a la asignación de `GridItemsLayout` desde C#. Se declaró `GridItemsLayout` con dos columnas directamente en `HomePage.xaml`, manteniendo la alternancia a lista lineal para Reservas y Pedidos. La hipótesis es que la sesión de Visual Studio había aplicado XAML sin reiniciar la lógica C#; se necesita comprobarlo visualmente tras iniciar una sesión nueva.
- Se identificó la instancia de `ConectaServicios.App.exe` que bloqueaba la salida normal de Visual Studio. Se cerró solo ese proceso y `dotnet build` del proyecto MAUI Windows terminó con cero errores y advertencias en la ruta habitual. Pendiente inspeccionar las dos columnas y la navegación en una nueva ejecución desde Visual Studio; el intento de automatizar la ventana de Visual Studio no ofreció estado accesible.

### Ajuste de densidad según tres comparaciones — 1 de diciembre de 2026

- Las nuevas capturas confirman que el catálogo de servicios ya aparece en dos columnas. El propietario pidió reducir la altura de la cabecera, del contenido de cada ficha y de la navegación inferior, usando la app de Mercado Libre como referencia de proporciones.
- Se compactaron avatar, búsqueda y pestañas de Servicios/Productos. Las pestañas usan texto con un indicador inferior. Las fichas redujeron imagen, márgenes y tipografía; la acción queda en un botón circular sobre la foto para evitar una fila completa al pie. La navegación inferior pasó a 54 px y perdió los fondos de tarjeta por elemento.
- Verificación: `dotnet build src/ConectaServicios.App/ConectaServicios.App.csproj -f net10.0-windows10.0.19041.0 --no-restore -v:q` terminó con 0 errores y 0 advertencias; `git diff --check` pasó. Pendiente comprobar el tamaño y los toques en una nueva ejecución desde Visual Studio y ajustar según esa observación. La ampliación visual sigue abierta.
- Aclaración posterior del propietario: la referencia de Mercado Libre corresponde específicamente a productos. Se separó la presentación de la ficha compartida: la foto de producto crece a 154 px y su ficha muestra nombre, precio y disponibilidad, sin categoría genérica ni descripción corta; los servicios conservan categoría, negocio y duración con foto de 112 px. La compilación MAUI Windows volvió a pasar con 0 errores y 0 advertencias. Pendiente comprobar ambas fichas en pantalla.

### Identidad turquesa aplicada — 1 de diciembre de 2026

- El propietario eligió la demostración que une turquesa luminoso y verde petróleo. Se aplicó `#22C9B5` a la cabecera del catálogo, `#08776F` a botones, selección, enlaces y precios, `#FAFAF7` al fondo y `#DDF7F2` a fondos suaves. Se actualizaron los estilos compartidos, las pantallas, el logotipo SVG, el icono SVG y el marcador del mapa. Los colores de éxito, error y advertencia conservan su significado.
- Contrastes calculados: texto `#30251F` en cabecera `#22C9B5` 7,16:1; texto principal en fondo `#FAFAF7` 14,24:1; texto secundario `#5A615E` en blanco 6,35:1; blanco en acción `#08776F` 5,41:1. Estas combinaciones superan 4,5:1 para texto normal. Windows y Android `android-arm64` compilaron con 0 errores y 0 advertencias. Pendiente comprobar visualmente desde Visual Studio.

### Tarjeta completa como acción — 1 de diciembre de 2026

- El propietario observó que las flechas circulares sobre las fotos sobran porque la tarjeta completa debe abrir el detalle. Se retiró el botón superpuesto y se vinculó el toque del borde de `CatalogCard` al comando existente de producto o servicio, con la misma descripción accesible.
- MAUI Windows compiló con 0 errores y 0 advertencias. Pendiente confirmar el toque sobre foto y texto en una sesión nueva de Visual Studio; la compilación no valida la interacción en ejecución.

### Detalle de producto según la referencia — 1 de diciembre de 2026

- El propietario aportó seis capturas de un único detalle de producto de Mercado Libre y comparó esa jerarquía con la ficha actual. Se redujo la foto principal de 310 a 230 px y se colocaron nombre, precio y disponibilidad inmediatamente debajo. La barra fija de compra se conserva. Se eliminó la segunda flecha que `MauiProgram` añadía encima de la flecha propia del detalle.
- El catálogo público de productos ahora devuelve `Negocio` desde `dbo.Negocio.NombreComercial`; el cliente lo muestra como vendedor sin intentar deducirlo con una búsqueda del mapa. Los relacionados se consultan por `negocioId` y se presentan como tarjetas horizontales con imagen, nombre y precio. Para textos que lleguen con mojibake UTF-8/Latin-1, la ficha aplica una corrección de visualización solo cuando la decodificación no introduce caracteres de reemplazo. No se generó un vendedor ficticio: se muestra el negocio real asociado al producto.
- API, MAUI Windows y MAUI Android `android-arm64` compilaron con 0 errores y 0 advertencias; `git diff --check` pasó. Pendiente reiniciar la API y la app, confirmar que el nombre comercial y los relacionados aparecen con los datos locales, y comprobar la interacción en una pantalla real. La ampliación visual sigue abierta.

### Encabezado del detalle y contacto — 1 de diciembre de 2026

- El propietario precisó que esta etapa se centra en la barra superior: sobre la foto permanece transparente y al desplazarse toma el turquesa `#22C9B5`. Se añadieron accesos a búsqueda de productos y WhatsApp junto a la flecha existente. Búsqueda vuelve al Inicio y enfoca su buscador de productos.
- El botón WhatsApp usa el teléfono de una sede activa del negocio vendedor, priorizando la sede principal. El catálogo de productos ahora expone ese dato opcional. Se aceptan números móviles peruanos de nueve dígitos con prefijo 51 y números internacionales con `+`; el enlace abre `wa.me` con un mensaje sobre el producto. Si el negocio no registró un número válido, el botón informa de ello sin abrir un chat ajeno. Los scripts de muestra no cargan teléfonos de sede; la base local no respondió en esta sesión, así que el chat real sigue pendiente de comprobar.
- API, MAUI Windows y MAUI Android `android-arm64` compilaron con 0 errores y 0 advertencias; `git diff --check` pasó. Pendiente reiniciar API y app y comprobar transición, foco del buscador y apertura del chat con una sede que tenga teléfono válido.

### Corrección de desplazamiento en producto — 1 de diciembre de 2026

- El propietario aclaró que el salto instantáneo del encabezado y la barra de compra anclada no corresponden a la referencia. El encabezado ahora interpola su opacidad entre 0 y 180 px de desplazamiento; el fondo de los botones se desvanece en el mismo tramo. Comprar ahora y Agregar al carrito pasan al contenido, después de disponibilidad y antes del vendedor, en dos filas de ancho completo. Se retiró la barra fija inferior.
- MAUI Windows y Android `android-arm64` compilaron con 0 errores y 0 advertencias. Pendiente verificar visualmente la transición y el desplazamiento de ambas acciones en ejecución; esta compilación no confirma la animación ni los toques.

### Información principal y secciones del producto — 1 de diciembre de 2026

- El propietario señaló en dos capturas la cantidad, acciones de compra, vendedor, condiciones, relacionados y el corazón con cifras junto al nombre. Se añadió un selector de cantidad en el detalle. Su valor llega al carrito y al modal de compra; el aviso del carrito refleja las unidades realmente añadidas. Se añadió el corazón como favorito guardado en preferencias del dispositivo, sin sincronización con una cuenta.
- El catálogo devuelve unidades entregadas reales por producto y por negocio. La ficha las muestra cuando existen y declara «Sin ventas registradas» si no existen. Como no hay valoraciones de producto en la API, muestra «Sin opiniones» en lugar de inventar puntuaciones. Bajo el vendedor se explican el seguimiento de pedidos y la elección de modalidad/destino, que sí corresponden al flujo actual; no se afirman devoluciones o protección comercial aún inexistentes. Los relacionados muestran un símbolo de respaldo cuando no carga la foto.
- API, MAUI Windows y Android `android-arm64` compilaron con 0 errores y 0 advertencias. Pendiente ejecutar con API y base local para validar los conteos de ventas, el límite de cantidad, la persistencia del favorito, imágenes y acciones en la interfaz.

### Diagnóstico de inicio de API — 1 de diciembre de 2026

- Durante la revisión se inició una instancia temporal de la API en `localhost:5143`. Visual Studio informó `Failed to bind to address http://127.0.0.1:5143: address already in use` al intentar iniciar otra instancia. Se detuvo la instancia temporal y `netstat` ya no mostró un proceso escuchando en el puerto 5143. El perfil de Visual Studio puede iniciarse de nuevo.
- La instancia temporal respondió HTTP 200 en `/api/productos`, en el filtro por negocio y en `/api/servicios`. La base Demo contiene texto mojibake real en algunos nombres y descripciones (`Banda elÃ¡stica`); es un problema de datos separado del conflicto de puerto. Pendiente corregir esa codificación de forma controlada y repetir una prueba de inicio desde Visual Studio.

### Página del vendedor y categorías — 1 de diciembre de 2026

- El propietario pidió que el nombre en «Vendido por» abra la tienda del negocio, y que después de relacionados y detalles haya otra tarjeta del vendedor con logo, productos y acceso a la misma tienda. Se añadieron ambos accesos. Los productos relacionados priorizan la misma categoría que el producto abierto; la tarjeta inferior presenta dos productos del negocio y un enlace visual a la tienda.
- La nueva `SellerPage` muestra el nombre y logo del negocio, un producto destacado y todos sus productos reales. Permite ordenar por ventas registradas, precio o nombre. La pestaña Categorías agrupa los productos usando el nombre de categoría que ahora entrega el catálogo público y permite abrir cada grupo sin salir de la página. No se mostraron seguidores, descuentos, cuotas o envío gratis que no estén respaldados por datos del sistema.
- La app compiló para Windows y Android `android-arm64` con 0 errores y 0 advertencias. La API compiló con 0 errores y 0 advertencias hacia una salida aislada porque su proceso de Visual Studio mantenía ocupada la salida habitual. Pendiente reiniciar API y app, comprobar la respuesta con categoría, las fotos, los toques, el orden y los filtros en ejecución. No se detuvo la API del usuario.

### Contenedor del vendedor integrado — 1 de diciembre de 2026

- El propietario comparó la sección del vendedor de Mercado Libre, de ancho completo y separadores horizontales, con la tarjeta pequeña y redondeada de ConectaServicios. Se movió la sección del vendedor fuera del bloque con márgenes interiores, se retiró el borde de tarjeta, se dio fondo de superficie a todo el ancho y se aumentaron las miniaturas de sus productos a 74 px con líneas divisorias. La sección completa sigue abriendo la tienda del vendedor.
- MAUI Windows y Android `android-arm64` compilaron con 0 errores y 0 advertencias. Pendiente verificar visualmente el ancho, las separaciones y el toque de la sección en la app ejecutada.

### Modos cliente y vendedor en MAUI — 2 de diciembre de 2026

- El avatar ofrece «Empezar a vender» a una cuenta sin perfil de prestador y abre el formulario existente con esa sesión. Tras activarlo, «Cambiar a modo vendedor» abre el panel de gestión existente. Desde «Opciones de cuenta» del panel se puede volver al mismo Inicio. El modo vive en la navegación y al iniciar sesión se entra en modo cliente. Bienvenida muestra «Empezar a vender» sin sesión y «Activar perfil de vendedor» con sesión.
- En el Pixel 7, una cuenta de prueba activó el perfil (`POST /api/cuenta/prestador` → 201), conservó ambos perfiles en el mismo ID y alternó entre los modos. Lucía alternó, abrió el panel de su negocio y, tras cerrar la app e iniciar sesión de nuevo, entró en modo cliente. Se comprobó que los controles del menú quedan accesibles dentro de las áreas seguras del emulador. Capturas y registro en `artifacts/modos-app/`.
- La solución compiló en Debug para API, Windows y Android con 0 errores y 0 advertencias. Por HTTP en una base temporal se verificó el 403 al comprar en el negocio propio y la aprobación y el rechazo con las tarjetas de prueba. Windows se verificó por compilación. El cambio funcional se limita a MAUI y la base `ConectaServicios_Demo` quedó intacta. El tag `v1.1-pre-modos` identifica el estado previo.

### Solicitudes de prestador y revisión administrativa — fase API y SQL

- `POST /api/cuenta/prestador` crea una solicitud pendiente y conserva el perfil cliente. Un administrador activo puede revisar la cola, aprobar o rechazar con motivo. Los permisos vigentes se consultan por petición. El acceso como titular requiere aprobación y los roles delegados se conservan.
- La 018 se ejecutó en una temporal vacía de prestadores y luego se cargaron los seeds. Reaplicar la 018 conservó los estados pendiente, aprobado y rechazado. En otra temporal, un inventario distinto devolvió 51018 y conservó el esquema y la fila existente, sin ejecutar la aprobación en bloque. La Demo principal queda pendiente de inventario nuevo, respaldo con verificación y despliegue. Si aparece otro `CuentaId`, consultar al propietario antes de incluirlo.
- API, Windows y Android compilaron con cero errores y advertencias. Pasaron 31 grupos de Cuentas, 21 de Servicios y 13 de Direcciones y Negocios. Por HTTP, Lucía, Carlos y Rosa iniciaron sesión y accedieron a negocios, agenda, reservas y pedidos en la temporal. `prestador.demo@` queda fuera del ensayo y conserva su marcador original. El ciclo completo con empleados pasó 17 grupos y volvió a detenerse en la expectativa heredada 201/409 para dos altas de pedido que hoy devuelven 201/201. Registros en `artifacts/solicitudes-prestador/`.
- Punto de decisión el 6 de diciembre de 2026, hora de Lima. El ensayo completo sigue pendiente. Etiquetar `v1.1-exposicion` solo con el ensayo completo aprobado. Si no pasa, usar `v1.0-exposicion` para la exposición.

### Solicitudes de prestador — fase App

- Bienvenida queda con Exploración, Ingresar y Crear cuenta. La solicitud vive en «Mi cuenta y gestión» y requiere un cliente con sesión. La solicitud pendiente muestra fecha y bloquea otro envío. La rechazada muestra el motivo y la fecha de revisión. El selector del avatar consulta el permiso aprobado. El administrador revisa la cola desde «Mi cuenta y gestión → Administración».
- Compilación de API, Windows y Android con cero errores y advertencias. En el Pixel 7 se probaron Bienvenida como invitado, solicitud pendiente, aprobación en otra sesión y cambio de modo con la sesión original. Desde la cola en el emulador se aprobaron y rechazaron solicitudes. El motivo mostrado coincide con la API. Un proxy temporal acortó la sesión en el cliente y confirmó que el envío vencido muestra el aviso y no crea una solicitud. Por HTTP se comprobaron 401 sin sesión, 403 en la cola con un cliente y 409 al reenviar como pendiente o rechazado. Capturas y registros en `artifacts/solicitudes-app/`.
- Dos cuentas de rechazo reservadas para el ensayo quedaron sin solicitud en la base temporal. Lucía, Carlos y Rosa conservaron sus perfiles aprobados. La Demo principal sigue sin la migración 018. El proxy de caducidad se retiró tras la prueba.

### Ensayo de solicitudes en ConectaServicios_Demo

- Inventario previo confirmado con cuatro perfiles, `CuentaId` 1, 8, 11 y 12. Respaldo `COPY_ONLY` con `CHECKSUM` y `RESTORE VERIFYONLY` válido. Se aplicó 017 como dependencia de las aceptaciones y luego 018. Los cuatro perfiles quedaron aprobados y las dos restricciones de la 018 quedaron habilitadas y validadas. Ruta del respaldo y consultas en `artifacts/ensayo-dia4/`.
- Lucía, Carlos y Rosa conservaron `esPrestador=true` y abrieron sus paneles en el Pixel 7. La nueva cuenta de ensayo 16 se registró, solicitó el perfil y la aprobó el administrador 6 desde la App. La cuenta activó modo vendedor, creó el negocio 5 con su primera sede y consultó Pedidos.
- Al crear el negocio, el selector mantuvo la lista vacía incluso con «Actualizar». Volver a modo cliente y entrar de nuevo a vendedor permitió abrir el negocio. `GET /api/notificaciones` dio 500 por falta de `dbo.NotificacionCompra` de la 016. El paso de compra y pago no se ejecutó en este ensayo de prestadores. Sigue pendiente decidir el tag tras revisar estos hallazgos.

### Diagnóstico de la 016 y recarga del panel vendedor

- Se restauró un respaldo verificado de la Demo con 017 y 018 aplicadas y sin 016. En el clon, aprobar el pago de un pedido devolvió 500 por `Invalid object name 'dbo.NotificacionCompra'`. El pago quedó pendiente, sin eventos ni descuento de stock. Rechazar el pago de un pedido y aprobar el pago de una reserva de servicio devolvieron 200.
- Con 016 aplicada solo al clon, la misma aprobación con el mismo `EventoId` devolvió 200. Repetirla conservó un evento, un descuento y dos notificaciones. El titular emitió el comprobante con 201 y el cliente lo consultó con 200. La Demo principal queda pendiente de aplicar 016. Evidencia en `artifacts/diagnostico-016/`.
- El selector de negocios vuelve a consultar la API al regresar del formulario y al pulsar «Actualizar», usando el mecanismo de recarga de la pantalla existente. El cambio se limita a MAUI.

### Cierre v1.1-exposicion — 2 de diciembre de 2026

- Se aplicó 016 en `ConectaServicios_Demo` después de un respaldo fresco `COPY_ONLY` con `CHECKSUM` y `RESTORE VERIFYONLY` satisfactorio. Las migraciones 017 y 018 ya estaban aplicadas.
- En la base principal, el pedido 8 y el pago 14 confirmaron aprobación 200, un evento, dos avisos visibles, un solo descuento de stock tras repetir el mismo `EventoId` y boleta `B001-1` emitida y consultada con 201/200. La reserva 12 y el pago 15 confirmaron aprobación 200, un evento y boleta `B001-2` con 201/200.
- Los cuatro casos del cierre pasaron. Se publicó `v1.1-exposicion` y se comprobó en GitHub que apunta a `c20295a`. Ruta del respaldo, migración, prueba y tag en `artifacts/cierre-v11/`.

- Android ya usa el icono propio de ConectaServicios. El manifiesto referencia las variantes normal y redonda que genera MAUI. Se verificó el APK instalado por SHA-256 y el icono visible en la información de la aplicación del Xiaomi (`artifacts/icono-android/icono-xiaomi.png`).

### Ubicación en vivo en el mapa

- Al abrir el mapa se solicita ubicación mientras la app está en uso. La primera posición centra el mapa y un punto verde con pulso se mueve con las actualizaciones. El mapa sigue disponible sin permiso. La escucha termina al salir del mapa o al pasar la app a segundo plano. Reutiliza las consultas de sedes y radios existentes.
- API, Windows y Android compilaron en Debug con cero errores y advertencias. Android Release para el hotspot también compiló sin incidencias. En el Pixel 7 se probó el permiso denegado, el permiso concedido, el movimiento entre dos posiciones simuladas y la baja de los proveedores GPS y de red al salir del mapa. Capturas, registro y APK en `artifacts/mapa-en-vivo/`. Windows se verificó por compilación y el APK Release quedó sin instalar en el Xiaomi.
