# Revisión de requisitos y normalización de ConectaServicios

Fecha de revisión 16 de noviembre de 2026.

La base principal del proyecto es `ConectaServicios_Demo` en `.\SQLEXPRESS`, según la decisión del propietario. Conserva su nombre técnico y los datos ficticios iniciales. El nombre de la base y la marca extendida `ConectaServicios.Demo` describen su origen. El script `003_demo.sql` sigue siendo un generador optativo de datos ficticios.

## Resultado tras la migración 004

El 16 de noviembre se aplicó la migración 004_3fn.sql a la base principal. Bajo las dependencias funcionales documentadas en este caso, las relaciones almacenadas son compatibles con 3FN. Se corrigieron los dos hechos que se podían deducir de otros atributos.

| Relación | Representación vigente |
| --- | --- |
| ComprobanteTributario | La serie determina el tipo. TipoComprobante es una columna calculada sin persistencia. La numeración es única por EmisorRuc, Serie y Correlativo. Al insertar se proporciona la serie y al consultar se puede seguir leyendo el tipo. |
| Reserva y ReservaDomicilio | Cada reserva identifica al cliente. ReservaDomicilio tiene como clave ReservaId y almacena exclusivamente su DireccionId. Se exige que el domicilio pertenezca al cliente y que el servicio admita esa atención al asignarla. La vista dbo.ReservaConModalidad reconstruye la dirección y la modalidad mediante una unión externa. Para crear una reserva a domicilio se insertan reserva y domicilio en la misma transacción. |

PrecioAcordado y la identidad fiscal declarada corresponden al momento de la operación. El estado actual y sus eventos se conservan en relaciones distintas y el trigger registra los cambios de estado. Las reglas funcionales pendientes de la aplicación y del negocio se detallan en el diagnóstico inicial.

La base principal tenía una reserva en local, cero domicilios de reserva y cero comprobantes antes y después del cambio. DBCC CHECKCONSTRAINTS terminó sin infracciones. Se verificaron el registro, el inicio de sesión, el catálogo y la concurrencia de reservas mediante la API en una base separada.

## Diagnóstico inicial anterior a la migración 004

La matriz de requisitos, el inventario, las dependencias y el orden de corrección que siguen documentan el esquema previo. El punto 3 del orden de corrección ya se atendió.

## Alcance y evidencia

Se contrastó el documento del caso práctico con los scripts del repositorio, la configuración de la API y el esquema instalado. Se consultó la base principal en lectura y se hicieron pruebas de escritura exclusivamente en una base temporal separada.

El esquema principal tiene 23 tablas, 36 claves foráneas, 43 restricciones CHECK y seis triggers activos. Todas las claves foráneas y CHECK están habilitadas y verificadas. DBCC CHECKCONSTRAINTS terminó sin señalar infracciones. Las vistas de control devolvieron cero turnos solapados y cero turnos fuera de horario. La base contenía dos servicios y cero reservas en el momento de la inspección.

Las columnas del esquema principal coinciden en nombre, tipo, longitud y nulabilidad con las del esquema de prueba. Las definiciones de los seis triggers coinciden. Esta comparación cubre esos atributos y el comportamiento ensayado. Las pruebas de concurrencia de reservas se habían ejecutado durante el primer entregable.

La instancia instalada es SQL Server Express 2025, versión 17.0.1000.7, y la base principal usa nivel de compatibilidad 170. El caso pide SQL Server 2022. La prueba anterior de la API con compatibilidad 160 aporta evidencia de compatibilidad, pero falta verificar con un motor SQL Server 2022 si la versión forma parte de la evaluación.

## Correspondencia con los 48 requisitos del caso

“Representado” significa que el modelo guarda la información. “Operativo” añade soporte en la API y el cliente del primer entregable. Las reglas cuya ejecución corresponde a permisos o flujos de aplicación se señalan por separado.

| N.º | Requisito | Resultado de la revisión |
| --- | --- | --- |
| 1 | Registro de clientes | Operativo. Cuenta y Cliente se crean juntos mediante la API. |
| 2 | Reserva de servicios | Operativo para atención en local. |
| 3 | Prestadores registran sus negocios | Representado por Prestador y Negocio. Falta el flujo del prestador. |
| 4 | Prestadores publican su oferta | Representado por Servicio y Producto. Falta la administración de la oferta. |
| 5 | Prestadores administran la agenda | Representado por Horario y Turno. Falta la interfaz y autorización del prestador. |
| 6 | Modelo conceptual | Existe la presentación. Debe reflejar los cambios finales que resulten de esta revisión. |
| 7 | Modelo lógico | Existe el diagrama. Falta sincronizar StockDisponible y AsignadoPorCuentaId incorporados en la migración. |
| 8 | Modelo físico en SQL Server 2022 | Scripts disponibles. Motor actual 2025, pendiente de verificar en 2022. |
| 9 | Base para proyecto API | Operativo mediante ASP.NET Core y EF Core. |
| 10 | Aspiración comercial | Es texto comercial, sin obligación de almacenar miles de clientes. |
| 11 | Cuentas | Representado por Cuenta. |
| 12 | Perfiles de cliente | Representado por Cliente con PK y FK CuentaId. |
| 13 | Prestadores | Representado por Prestador. |
| 14 | Independiente o empresa | CHECK de tipo y campos obligatorios según tipo. |
| 15 | Negocios | Representado por Negocio. |
| 16 | Categorías | Representado por Categoria. Falta exigir que Ambito sea compatible con Servicio o Producto. |
| 17 | Servicios | Representado por Servicio. Catálogo consultable desde la app. |
| 18 | Profesionales | Representado por Profesional. Falta proteger modificaciones del negocio de un profesional ya vinculado. |
| 19 | Turnos | Representado por Turno, con controles de intervalo y horario. |
| 20 | Reservas | Representado por Reserva, con consulta privada por cliente. |
| 21 | Historial de estados | Trigger registra creación y cambios en la misma transacción. |
| 22 | Valoraciones | Tabla presente, una por reserva y calificación de 1 a 5. Falta el flujo de valoración. |
| 23 | Una cuenta puede ser cliente y prestador | Permitido por perfiles independientes con la misma CuentaId. Falta alta del perfil prestador por API. |
| 24 | Administrador interno | Perfil disponible y cuenta asignadora añadida. Falta el flujo interno de asignación. |
| 25 | Sin autoregistro de administrador | La API de registro crea exclusivamente Cliente. El modelo por sí solo requiere permisos adecuados de escritura para el acceso SQL. |
| 26 | Cada reserva comprende un servicio | ServicioId obligatorio y FK. |
| 27 | Cada reserva comprende un profesional | Se obtiene mediante Turno, Horario y Profesional. El trigger exige que brinde el servicio. |
| 28 | Cada reserva comprende un turno | TurnoId obligatorio y FK. |
| 29 | Capacidad uno | UNIQUE en TurnoId. La prueba previa concurrente de API devolvió exactamente 201 y 409. |
| 30 | Atención base en local | Modalidad EN_LOCAL predeterminada, con dirección de la sede a través del horario. |
| 31 | Duración del turno igual al servicio | Se valida al crear o cambiar la reserva. Una modificación posterior de Servicio.DuracionMinutos puede romper la igualdad. |
| 32 | Inicio en Iquitos | Ubigeo 160101 inicial y consultas de API filtradas a ese distrito. El esquema admite futuras zonas. |
| 33 | Precios en soles | Convención única PEN, decimal y visualización S/. La base carece de un campo de moneda, coherente mientras el alcance sea una sola moneda. |
| 34 | Fechas en UTC | Nombres, defaults y API siguen UTC para instantes. Horarios recurrentes usan hora local y vigencia DATE, conforme al conceptual. SQL DATETIME2 admite valores manuales de cualquier origen. |
| 35 | Presentación en hora de Perú | MAUI convierte a SA Pacific Standard Time. |
| 36 | Cobro en línea | Pago representa intentos y estados. Falta la integración real de pasarela y el tratamiento de sus notificaciones. |
| 37 | Comprobantes tributarios | Tabla y controles básicos presentes. Falta emisión electrónica e integración. Una fila SQL no acredita emisión. |
| 38 | Atención a domicilio | Modelo valida modalidad, autorización del servicio y propiedad de la dirección. La API y MAUI actuales reservan en local. |
| 39 | Múltiples sedes | Corregido el índice de sede principal. Falta imponer la regla conceptual de al menos una sede al activar un negocio. |
| 40 | Catálogo de servicios | Operativo en la API y MAUI. |
| 41 | Catálogo de productos | Producto y StockDisponible presentes. Falta consulta y administración en la aplicación. |
| 42 | Gestionar solicitudes dentro de la plataforma | Operativo para reservas creadas por el cliente. Falta el flujo de gestión del prestador. |
| 43 | Catálogo centralizado | Consulta central de servicios disponible. Productos pendientes en la aplicación. |
| 44 | Impedir comprometer el mismo horario | Creación de turnos solapados protegida por trigger. Falta proteger cambios posteriores de negocio de las entidades relacionadas. |
| 45 | Encontrar un servicio | Búsqueda por servicio, negocio o categoría disponible. |
| 46 | Comparar precios | Catálogo muestra precio y duración de cada servicio. |
| 47 | Ver disponibilidad | API devuelve turnos futuros libres y compatibles. La reserva vuelve a comprobar la disponibilidad. |
| 48 | Consultar estado sin desplazarse | Mis reservas muestra el estado y limita la consulta al cliente titular. |

## Normalización

La normalización se evalúa mediante claves candidatas y dependencias funcionales. Tener claves primarias y foráneas por sí solo no demuestra 3FN. Para esta revisión se asumieron las dependencias descritas en el caso y las impuestas por el esquema.

Los atributos son escalares y no se observaron grupos de columnas repetidos ni listas de identificadores dentro de una columna. La relación de muchos profesionales con muchos servicios está separada en ProfesionalServicio. Son decisiones compatibles con 1FN.

La PK compuesta de ProfesionalServicio contiene exclusivamente ProfesionalId y ServicioId, sin atributos que dependan de una parte de esa clave. Los índices únicos filtrados de los perfiles expresan unicidad condicional para valores informados y deben analizarse dentro de ese subconjunto.

| Tabla o conjunto | Dependencias principales y valoración |
| --- | --- |
| Cuenta | CuentaId determina los datos de cuenta. Correo es clave alternativa. Compatible con 3FN bajo el caso. |
| Cliente | CuentaId determina dirección predeterminada y fecha de alta. Compatible con 3FN bajo el caso. |
| Prestador | CuentaId determina tipo y datos del prestador. RUC y documento tienen unicidad condicional. Compatible bajo las reglas actuales de identidad. |
| Administrador | CuentaId determina fecha y cuenta asignadora. Compatible con 3FN. La procedencia histórica puede quedar desconocida. |
| Departamento | DepartamentoId y Nombre son claves alternativas. Compatible con 3FN. |
| Provincia | ProvinciaId determina departamento y nombre. La pareja DepartamentoId y Nombre identifica la provincia. Compatible con 3FN. |
| Distrito | DistritoId determina provincia y nombre. ProvinciaId y Nombre forman clave alternativa. Compatible con 3FN. |
| Direccion | DireccionId determina propietario, distrito, línea y coordenadas. El distrito conduce a provincia y departamento mediante sus tablas. Compatible con 3FN. |
| Negocio | NegocioId determina prestador, nombre y estado. PrestadorId y NombreComercial forman clave alternativa. Compatible con 3FN. |
| Sede | SedeId y DireccionId identifican la sede. NegocioId y Nombre forman clave alternativa. Compatible con 3FN. Unicidad de sede principal es regla adicional. |
| Categoria | CategoriaId y Nombre son claves alternativas. Cada una determina Ambito. Compatible con 3FN. |
| Servicio | ServicioId y la pareja NegocioId, Nombre identifican la oferta. Precio y duración corresponden a esa oferta. Compatible con 3FN. |
| Producto | ProductoId y la pareja NegocioId, Nombre identifican el producto. StockDisponible corresponde a existencias globales de ese producto. Compatible mientras el alcance no exija stock por sede. |
| Profesional | ProfesionalId identifica el perfil por negocio. Con cuenta, los nombres se consultan en Cuenta y el CHECK evita guardarlos duplicados aquí. Compatible bajo esa dependencia condicional. |
| ProfesionalServicio | Clave ProfesionalId, ServicioId. Relación asociativa compatible con 3FN. |
| Horario | HorarioId determina profesional, sede, día, horas y vigencia. Compatible con 3FN. |
| Turno | TurnoId determina horario e intervalo concreto. Compatible con 3FN bajo el caso. |
| Reserva | ReservaId y TurnoId son claves alternativas. PrecioAcordado es el precio de esa operación. Hay redundancias deliberadas de estado actual e historial y de titular de dirección para domicilio, que requieren documentar su sincronización. |
| EstadoReserva | Codigo determina Descripcion y EsFinal. Compatible con 3FN. |
| HistorialEstadoReserva | HistorialId determina reserva, estado, actor, fecha y motivo del evento. Compatible con 3FN como registro de eventos. |
| Valoracion | ReservaId determina calificación, comentario y fecha. Compatible con 3FN. |
| Pago | PagoId determina reserva, monto, método, referencia y estado. Una reserva admite varios intentos. Compatible bajo el caso. |
| ComprobanteTributario | ComprobanteId y PagoId son claves alternativas. Existe una dependencia adicional Serie determina TipoComprobante, impuesta por CK_Comprobante_Serie. Impide certificar 3FN estricta en la representación actual. |

En ComprobanteTributario, B001 siempre implica BOLETA y F001 siempre implica FACTURA bajo el CHECK actual. Serie no identifica un comprobante. Por tanto, el tipo depende de un atributo que carece de unicidad. Además, la numeración natural mínima es EmisorRuc, Serie, Correlativo. TipoComprobante depende de una parte de esa clave y el problema afecta también el análisis estricto de 2FN al considerar todas las claves candidatas. Una corrección posible es derivar el tipo desde la serie y simplificar la clave de numeración, conservando el campo expuesto en las consultas. La migración correspondiente requiere revisar consumidores y datos existentes.

PrecioAcordado preserva el importe de una reserva aunque cambie el precio del catálogo. Los nombres de emisor y receptor de un comprobante deben interpretarse como la identidad declarada al emitirlo. Un cambio posterior de datos maestros no debe alterar esos documentos. Estas dependencias temporales deben quedar explícitas al justificar la normalización.

Para reservas domiciliarias, DireccionId identifica a su propietario en Direccion y ese propietario debe coincidir con ClienteId. La pareja repetida permite imponer una FK compuesta, pero constituye redundancia condicional. Una demostración académica estricta debe considerar separar el domicilio de la reserva o justificar esta decisión. Estado actual y último evento del historial también representan el mismo hecho actual mediante dos estructuras. El trigger sincroniza las escrituras ordinarias de Reserva y la copia del estado facilita las consultas.

## Hallazgos reproducidos

Las escrituras de esta sección se probaron en una base temporal con instalación y semilla idénticas. Cada muestra terminó en ROLLBACK.

| Hallazgo | Resultado | Corrección propuesta |
| --- | --- | --- |
| Negocio activo sin sede | Se insertó un negocio activo con cero sedes. | Crear negocio y primera sede en una transacción o permitir borrador y exigir sede al activarlo. |
| Clasificación incompatible | Se insertó Servicio asociado a Categoria con Ambito PRODUCTO. | Validar el ámbito al escribir oferta y al modificar la categoría. |
| Cambio de duración tras reservar | Una reserva válida quedó con turno de 30 minutos y servicio de 45 al actualizar el catálogo. | Conservar una versión de la oferta o impedir cambios que alteren reservas comprometidas. |
| Cambio de negocio del profesional | Un UPDATE de Profesional.NegocioId dejó siete horarios ligados a sedes de otro negocio. | Proteger cambios de Profesional, Servicio y Sede en todas las rutas de escritura. |
| Reapertura de estado final | ATENDIDA pudo volver a PENDIENTE. | Definir las transiciones permitidas antes de añadir una restricción. El caso no especifica una matriz completa. |

También se ejecutó database/pruebas_integridad.sql en la base temporal. Pasaron las comprobaciones de varias sedes y profesionales, historial de reserva, reintento de pago, comprobante aprobado y rechazo de solapamiento, turno bloqueado, duración incorrecta al reservar, domicilio no admitido, comprobante de pago rechazado y dos pagos aprobados simultáneamente en una reserva.

## Orden de corrección

1. Proteger cambios de datos relacionados que puedan invalidar horarios y reservas existentes.
2. Completar las reglas de negocio sobre sede obligatoria y ámbito de categoría.
3. Resolver la dependencia Serie y TipoComprobante y documentar las redundancias históricas y condicionales.
4. Acordar las transiciones de reserva y la política de cancelación. El UNIQUE actual conserva un turno ocupado por su reserva cancelada, de acuerdo con la cardinalidad de una reserva por turno del diseño actual.
5. Sincronizar los modelos conceptual y lógico con el esquema final.
6. Completar los flujos pendientes del prestador, catálogo de productos, valoraciones, domicilio, pagos y comprobantes en la API y MAUI.
7. Verificar con SQL Server 2022 si se mantiene ese requisito de versión.

## Fuentes

- Caso práctico local, C:/Users/Raifj/Desktop/MODELO CONCEPTUAL/Caso practico de una plataforma de reserva de servicios.docx.
- Reglas RN01 a RN12 de la presentación conceptual aportada.
- Scripts database/001_baseline.sql y database/002_integridad.sql, esquema vivo de ConectaServicios_Demo y rutas de la API.
- [Normalización de bases de datos en Microsoft Learn](https://learn.microsoft.com/en-us/industry/playbook/cross-industry/glossary#database-normalization).


