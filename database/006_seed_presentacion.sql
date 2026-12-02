:ON ERROR EXIT
/*
  SEED DE PRESENTACIÓN — BORRADOR PARA REVISIÓN, NO EJECUTADO.
  Requiere las migraciones 001, 002, 004 y 005. No modifica esos archivos.
  Personas, empresas, documentos, direcciones y operaciones son ficticios.
  Ubicación: Iquitos, Maynas, Loreto. Precios en soles; fechas guardadas en UTC.
  Acceso: <alias>.presentacion@conectaservicios.invalid
  Alias: admin, lucia, carlos, rosa, ana, diego, elena.
  Contraseña de estas cuentas ficticias: IquitosDemo2026!
  Hashes generados y verificados mediante PasswordHasher<Cuenta> de esta API.

  Ejecutar únicamente después de revisar y aprobar este archivo, en una
  sesión dedicada y con la API detenida durante la carga. El ALTER TABLE
  toma un bloqueo de esquema dentro de la transacción: otras sesiones no
  deben realizar reservas durante el seed. No forma parte del arranque API.

  EXCEPCIÓN EXCLUSIVA DEL SEED: se desactiva temporalmente y por nombre
  TR_Reserva_Registrar SOLO para insertar reservas históricas ATENDIDA,
  su historial y valoraciones. No cambia su definición ni la regla del modelo.
  Todos los demás triggers, índices, claves foráneas y CHECK permanecen activos.
  La reactivación es inmediata. Ante error se revierte toda la transacción
  (incluido el ALTER TABLE) y se asegura ENABLE antes de relanzar el error.
  Una desconexión que aborte la transacción también revierte la desactivación.

  Una marca transaccional evita duplicar la carga completa. Reejecutar no
  restablece contraseñas, stock, reservas ni fechas que el usuario haya cambiado.
  No renueva automáticamente turnos: crea disponibilidad para los 7 días
  siguientes a la PRIMERA ejecución aprobada.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

IF @@TRANCOUNT <> 0
    THROW 51010,N'Ejecute el seed en una sesión sin transacción previa.',1;
IF DB_ID() <= 4 OR NOT EXISTS (
    SELECT 1 FROM sys.extended_properties
    WHERE class=0 AND name=N'ConectaServicios.Demo' AND CONVERT(nvarchar(10),value)=N'1')
    THROW 51010,N'Seleccione una base de demostración de ConectaServicios.',1;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Ciclo.v1')
    THROW 51010,N'Primero aplique la migración 005.',1;
IF NOT EXISTS (SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'dbo.TR_Reserva_Registrar')
    AND parent_id=OBJECT_ID(N'dbo.Reserva') AND is_disabled=0)
    THROW 51010,N'El trigger de reservas debe existir y estar habilitado antes del seed.',1;
IF EXISTS (SELECT 1 FROM sys.triggers WHERE parent_class=1 AND is_disabled=1)
    OR EXISTS (SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
    OR EXISTS (SELECT 1 FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51010,N'Revise triggers y restricciones antes de cargar datos.',1;
IF SESSION_CONTEXT(N'CuentaId') IS NOT NULL OR SESSION_CONTEXT(N'Motivo') IS NOT NULL
    THROW 51010,N'Use una conexión nueva, sin contexto de auditoría previo.',1;

DECLARE @desactivado bit=0;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock int;
    EXEC @lock=sys.sp_getapplock @Resource=N'ConectaServicios.SeedPresentacion.v1',
        @LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
    IF @lock<0 THROW 51010,N'No se obtuvo el bloqueo del seed.',1;
    IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.SeedPresentacion.v1')
    BEGIN
        COMMIT;
        PRINT N'El seed ya fue aplicado; no se alteraron datos ni fechas.';
        RETURN;
    END;

    DECLARE @ahora datetime2=SYSUTCDATETIME();
    DECLARE @hoy date=CONVERT(date,@ahora AT TIME ZONE 'UTC' AT TIME ZONE 'SA Pacific Standard Time');
    DECLARE @alta datetime2=DATEADD(day,-30,@ahora);

    -- 1. Ubigeos y estados: reutilizar los catálogos existentes.
    IF NOT EXISTS (SELECT 1 FROM dbo.Departamento WITH(UPDLOCK,HOLDLOCK) WHERE DepartamentoId='16')
        INSERT dbo.Departamento(DepartamentoId,Nombre) VALUES ('16',N'Loreto');
    IF NOT EXISTS (SELECT 1 FROM dbo.Provincia WITH(UPDLOCK,HOLDLOCK) WHERE ProvinciaId='1601')
        INSERT dbo.Provincia(ProvinciaId,DepartamentoId,Nombre) VALUES ('1601','16',N'Maynas');
    IF NOT EXISTS (SELECT 1 FROM dbo.Distrito WITH(UPDLOCK,HOLDLOCK) WHERE DistritoId='160101')
        INSERT dbo.Distrito(DistritoId,ProvinciaId,Nombre) VALUES ('160101','1601',N'Iquitos');
    INSERT dbo.EstadoReserva(Codigo,Descripcion,EsFinal)
    SELECT e.Codigo,e.Descripcion,e.EsFinal FROM (VALUES
        ('PENDIENTE',N'Pendiente',0),('CONFIRMADA',N'Confirmada',0),
        ('ATENDIDA',N'Atendida',1),('CANCELADA',N'Cancelada',1),('RECHAZADA',N'Rechazada',1)
    ) e(Codigo,Descripcion,EsFinal)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.EstadoReserva WITH(UPDLOCK,HOLDLOCK) WHERE Codigo=e.Codigo);

    -- 2. Cuentas. Si un correo ya existe sin la marca del seed, abortar;
    -- nunca apropiarse de una cuenta previa ni sobrescribir sus credenciales.
    DECLARE @cuentas TABLE(Alias varchar(10) PRIMARY KEY,Nombres nvarchar(100),
        Paterno nvarchar(60),Materno nvarchar(60),Hash varchar(255),Id int NULL);
    INSERT @cuentas(Alias,Nombres,Paterno,Materno,Hash) VALUES
    ('admin',N'Mariana',N'Ríos',N'Vela','AQAAAAIAAYagAAAAEFfVBqm2rGEphvuRAd5pfwXt155LWsHoJisIY1IGgT4RUYxb7fjlJiGm/rGEpQIg4Q=='),
    ('lucia',N'Lucía',N'Mendoza',N'Paredes','AQAAAAIAAYagAAAAEK+SWJbVdMXp22BsJTEyQamSLGfaarZKMpu8Vtjf/reUeGuWHnQvnhM0a2vYfDd4DA=='),
    ('carlos',N'Carlos',N'García',N'Flores','AQAAAAIAAYagAAAAELgoIAXvIGIyxnuiXthq4ucGFfsNU4qF0W2lB1F64OSnr5DLR/BTrz8lZtbImhfYrg=='),
    ('rosa',N'Rosa',N'Rengifo',N'Díaz','AQAAAAIAAYagAAAAEPL2htVW3z6fOf6CdsKpI8adLiXMV7QFdimraV4OiyCRnls7sb5p9Tz+adBW6hH1Pg=='),
    ('ana',N'Ana',N'Sánchez',N'Ruiz','AQAAAAIAAYagAAAAELzzhsShv9rym4C3s5ppMtCCYpoZrR0PQjuiw50wDsQkiFaoh2ni2hF40sna/TQAPA=='),
    ('diego',N'Diego',N'Vargas',N'López','AQAAAAIAAYagAAAAEF0J6qZX1hjBF4ZsNTmKTDouVqk7MRHTaEXXXqAgIxqlQJM4NQhE6Kp0C/aT63beIQ=='),
    ('elena',N'Elena',N'Torres',N'Rojas','AQAAAAIAAYagAAAAEEbEHXb5dbVkiW8cp8PYBJxFDKnvqqlRXrP8rRR1oGqx3p5uAKuC5aF9bQkw4p2oNw==');
    IF EXISTS (SELECT 1 FROM dbo.Cuenta c WITH(UPDLOCK,HOLDLOCK) JOIN @cuentas x
        ON c.Correo=x.Alias+N'.presentacion@conectaservicios.invalid')
        THROW 51010,N'Ya existe un correo reservado para esta presentación. No se sobrescribe.',1;
    INSERT dbo.Cuenta(Correo,ContrasenaHash,Nombres,ApellidoPaterno,ApellidoMaterno,FechaRegistroUtc)
    SELECT Alias+N'.presentacion@conectaservicios.invalid',Hash,Nombres,Paterno,Materno,@alta FROM @cuentas;
    UPDATE x SET Id=c.CuentaId FROM @cuentas x JOIN dbo.Cuenta c
        ON c.Correo=x.Alias+N'.presentacion@conectaservicios.invalid';
    DECLARE @admin int=(SELECT Id FROM @cuentas WHERE Alias='admin'),
        @lucia int=(SELECT Id FROM @cuentas WHERE Alias='lucia'),
        @carlos int=(SELECT Id FROM @cuentas WHERE Alias='carlos'),
        @rosa int=(SELECT Id FROM @cuentas WHERE Alias='rosa'),
        @ana int=(SELECT Id FROM @cuentas WHERE Alias='ana'),
        @diego int=(SELECT Id FROM @cuentas WHERE Alias='diego'),
        @elena int=(SELECT Id FROM @cuentas WHERE Alias='elena');
    INSERT dbo.Cliente(CuentaId,FechaAltaUtc) SELECT Id,@alta FROM @cuentas WHERE Alias<>'admin';
    -- Inicialización explícita del administrador ficticio del seed.
    INSERT dbo.Administrador(CuentaId,AsignadoPorCuentaId,FechaAsignacionUtc) VALUES (@admin,@admin,@alta);
    INSERT dbo.Prestador(CuentaId,TipoPrestador,TipoDocumento,NumeroDocumento,Ruc,RazonSocial,FechaAltaUtc,EstadoSolicitud) VALUES
        (@lucia,'INDEPENDIENTE','DNI','00006101','10000006101',NULL,@alta,'APROBADO'),
        (@carlos,'EMPRESA',NULL,NULL,'20000006102',N'Amazonía Técnica Demo SAC',@alta,'APROBADO'),
        (@rosa,'INDEPENDIENTE','DNI','00006103','10000006103',NULL,@alta,'APROBADO');
    INSERT dbo.Direccion(CuentaId,DistritoId,Linea,Referencia,FechaRegistroUtc) VALUES
        (@ana,'160101',N'Jirón Napo 420, Iquitos',N'Domicilio ficticio de Ana — presentación',@alta),
        (@diego,'160101',N'Calle Putumayo 650, Iquitos',N'Domicilio ficticio de Diego — presentación',@alta);
    UPDATE c SET DireccionPredeterminadaId=d.DireccionId FROM dbo.Cliente c
        JOIN dbo.Direccion d ON d.CuentaId=c.CuentaId WHERE c.CuentaId IN (@ana,@diego);
    DECLARE @domicilioAna int=(SELECT DireccionPredeterminadaId FROM dbo.Cliente WHERE CuentaId=@ana);

    -- 3. Tres negocios, dos sedes por negocio y categorías compatibles.
    DECLARE @negocios TABLE(N int PRIMARY KEY,Prestador int,Nombre nvarchar(120),
        Categoria nvarchar(80),Id int NULL,Sede int NULL,SedeAuxiliar int NULL);
    INSERT @negocios(N,Prestador,Nombre,Categoria) VALUES
        (1,@lucia,N'Bienestar del Amazonas — Demo',N'Bienestar — Presentación'),
        (2,@carlos,N'Amazonía Técnica — Demo',N'Soporte técnico — Presentación'),
        (3,@rosa,N'Estilo Iquitos — Demo',N'Cuidado personal — Presentación');
    INSERT dbo.Categoria(Nombre,Ambito)
    SELECT Categoria,'AMBOS' FROM @negocios x
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Categoria WITH(UPDLOCK,HOLDLOCK) WHERE Nombre=x.Categoria);
    IF EXISTS(SELECT 1 FROM dbo.Categoria c JOIN @negocios n ON n.Categoria=c.Nombre WHERE c.Ambito<>'AMBOS')
        THROW 51010,N'Una categoría de presentación ya existe con ámbito incompatible.',1;
    DECLARE @n int=1,@negocio int,@dueno int,@direccion int,@sede int;
    WHILE @n<=3
    BEGIN
        SELECT @dueno=Prestador FROM @negocios WHERE N=@n;
        INSERT dbo.Negocio(PrestadorId,NombreComercial,Descripcion,FechaCreacionUtc)
        SELECT Prestador,Nombre,N'Negocio ficticio para presentar ConectaServicios en Iquitos.',@alta FROM @negocios WHERE N=@n;
        SET @negocio=CONVERT(int,SCOPE_IDENTITY());
        INSERT dbo.Direccion(DistritoId,Linea,Referencia,FechaRegistroUtc)
        VALUES ('160101',CONCAT(N'Jirón Próspero ',100+@n*20,N', Iquitos'),N'Sede ficticia del seed',@alta);
        SET @direccion=CONVERT(int,SCOPE_IDENTITY());
        INSERT dbo.Sede(NegocioId,DireccionId,Nombre,EsPrincipal,OfreceDelivery)
        VALUES (@negocio,@direccion,N'Iquitos Centro',1,1);
        SET @sede=CONVERT(int,SCOPE_IDENTITY());
        UPDATE @negocios SET Id=@negocio,Sede=@sede WHERE N=@n;
        INSERT dbo.Direccion(DistritoId,Linea,Referencia,FechaRegistroUtc)
        VALUES ('160101',CONCAT(N'Calle Tacna ',300+@n*20,N', Iquitos'),N'Sede auxiliar ficticia',@alta);
        SET @direccion=CONVERT(int,SCOPE_IDENTITY());
        INSERT dbo.Sede(NegocioId,DireccionId,Nombre,EsPrincipal,OfreceDelivery)
        VALUES (@negocio,@direccion,N'Iquitos Tacna',0,0);
        UPDATE @negocios SET SedeAuxiliar=CONVERT(int,SCOPE_IDENTITY()) WHERE N=@n;
        SET @n+=1;
    END;

    DECLARE @servicios TABLE(N int PRIMARY KEY,NegocioN int,Nombre nvarchar(120),Precio decimal(10,2),Id int NULL);
    INSERT @servicios(N,NegocioN,Nombre,Precio) VALUES
        (1,1,N'Evaluación de movilidad',65),(2,1,N'Sesión de estiramientos',50),
        (3,2,N'Diagnóstico de computadora',40),(4,2,N'Configuración de red doméstica',60),
        (5,3,N'Corte de cabello',25),(6,3,N'Peinado básico',35);
    INSERT dbo.Servicio(NegocioId,CategoriaId,Nombre,Descripcion,DuracionMinutos,Precio,AdmiteDomicilio)
    SELECT n.Id,c.CategoriaId,s.Nombre,N'Servicio ficticio de presentación; atención de 30 minutos.',30,s.Precio,1
    FROM @servicios s JOIN @negocios n ON n.N=s.NegocioN JOIN dbo.Categoria c ON c.Nombre=n.Categoria;
    UPDATE x SET Id=s.ServicioId FROM @servicios x JOIN @negocios n ON n.N=x.NegocioN
        JOIN dbo.Servicio s ON s.NegocioId=n.Id AND s.Nombre=x.Nombre;

    DECLARE @productos TABLE(N int PRIMARY KEY,NegocioN int,Nombre nvarchar(120),Precio decimal(10,2),Id int NULL);
    INSERT @productos(N,NegocioN,Nombre,Precio) VALUES
        (1,1,N'Banda elástica de ejercicio',18),(2,1,N'Pelota de masaje',15),
        (3,2,N'Cable USB-C',20),(4,2,N'Mouse óptico',35),
        (5,3,N'Champú de uso diario',22),(6,3,N'Peine de cuidado personal',8);
    INSERT dbo.Producto(NegocioId,CategoriaId,Nombre,Descripcion,Precio,ControlaStock,StockDisponible)
    SELECT n.Id,c.CategoriaId,p.Nombre,N'Producto ficticio; inventario inicial de 20 unidades.',p.Precio,1,20
    FROM @productos p JOIN @negocios n ON n.N=p.NegocioN JOIN dbo.Categoria c ON c.Nombre=n.Categoria;
    UPDATE x SET Id=p.ProductoId FROM @productos x JOIN @negocios n ON n.N=x.NegocioN
        JOIN dbo.Producto p ON p.NegocioId=n.Id AND p.Nombre=x.Nombre;

    -- 4. Profesionales con y sin cuenta. Identidad sin duplicar nombres de Cuenta.
    DECLARE @profesionales TABLE(N int PRIMARY KEY,NegocioN int,Cuenta int NULL,Sede int,Id int NULL);
    INSERT @profesionales(N,NegocioN,Cuenta,Sede)
    SELECT 1,1,@lucia,Sede FROM @negocios WHERE N=1 UNION ALL
    SELECT 2,2,@carlos,Sede FROM @negocios WHERE N=2 UNION ALL
    SELECT 3,3,NULL,Sede FROM @negocios WHERE N=3 UNION ALL
    SELECT 4,1,@elena,SedeAuxiliar FROM @negocios WHERE N=1;
    SET @n=1;
    WHILE @n<=4
    BEGIN
        INSERT dbo.Profesional(NegocioId,CuentaId,Nombres,ApellidoPaterno,ApellidoMaterno)
        SELECT b.Id,p.Cuenta,CASE WHEN p.Cuenta IS NULL THEN N'Milagros' END,
            CASE WHEN p.Cuenta IS NULL THEN N'Pinedo' END,CASE WHEN p.Cuenta IS NULL THEN N'Ruiz' END
        FROM @profesionales p JOIN @negocios b ON b.N=p.NegocioN WHERE p.N=@n;
        UPDATE @profesionales SET Id=CONVERT(int,SCOPE_IDENTITY()) WHERE N=@n;
        SET @n+=1;
    END;
    INSERT dbo.ProfesionalServicio(ProfesionalId,ServicioId)
    SELECT p.Id,s.Id FROM @profesionales p JOIN @servicios s ON s.NegocioN=p.NegocioN;
    INSERT dbo.Horario(ProfesionalId,SedeId,DiaSemana,HoraInicio,HoraFin,VigenciaDesde)
    SELECT p.Id,p.Sede,d.Dia,'09:00','13:00',CONVERT(date,@alta)
    FROM @profesionales p CROSS JOIN (VALUES(1),(2),(3),(4),(5),(6),(7)) d(Dia);

    -- 5. 224 turnos futuros de 30 minutos para los próximos siete días.
    -- Los días/horas se interpretan en Lima y se convierten a UTC.
    ;WITH fechas AS (
        SELECT DATEADD(day,d.N,@hoy) AS Fecha FROM (VALUES(1),(2),(3),(4),(5),(6),(7)) d(N)
    )
    INSERT dbo.Turno(HorarioId,FechaHoraInicioUtc,FechaHoraFinUtc)
    SELECT h.HorarioId,u.Inicio,DATEADD(minute,30,u.Inicio)
    FROM @profesionales p JOIN dbo.Horario h ON h.ProfesionalId=p.Id
    JOIN fechas f ON h.DiaSemana=((DATEDIFF(day,'19000101',f.Fecha)%7+7)%7)+1
    CROSS JOIN (VALUES(540),(570),(600),(630),(660),(690),(720),(750)) m(Minuto)
    CROSS APPLY(SELECT CONVERT(datetime2,DATEADD(minute,m.Minuto,CONVERT(datetime2,f.Fecha))
        AT TIME ZONE 'SA Pacific Standard Time' AT TIME ZONE 'UTC') AS Inicio) u;

    -- Tres turnos pasados (hace 5, 4 y 3 días), con profesional y servicio compatibles.
    DECLARE @historia TABLE(N int PRIMARY KEY,Profesional int,Servicio int,Cliente int,Prestador int,
        Inicio datetime2,Fin datetime2,Precio decimal(10,2),Turno int NULL,Reserva int NULL);
    INSERT @historia(N,Profesional,Servicio,Cliente,Prestador,Inicio,Fin,Precio)
    SELECT p.N,p.Id,s.Id,CASE WHEN p.N=2 THEN @diego ELSE @ana END,n.Prestador,
        u.Inicio,DATEADD(minute,30,u.Inicio),s.Precio
    FROM @profesionales p JOIN @negocios n ON n.N=p.NegocioN
    JOIN @servicios s ON s.N=2*p.N-1
    CROSS APPLY(SELECT CONVERT(datetime2,DATEADD(hour,10,CONVERT(datetime2,DATEADD(day,p.N-6,@hoy)))
        AT TIME ZONE 'SA Pacific Standard Time' AT TIME ZONE 'UTC') AS Inicio) u
    WHERE p.N<=3;
    INSERT dbo.Turno(HorarioId,FechaHoraInicioUtc,FechaHoraFinUtc)
    SELECT h.HorarioId,x.Inicio,x.Fin FROM @historia x JOIN dbo.Horario h ON h.ProfesionalId=x.Profesional
    WHERE h.DiaSemana=((DATEDIFF(day,'19000101',CONVERT(date,DATEADD(hour,-5,x.Inicio)))%7+7)%7)+1;
    UPDATE x SET Turno=t.TurnoId FROM @historia x JOIN dbo.Horario h ON h.ProfesionalId=x.Profesional
        JOIN dbo.Turno t ON t.HorarioId=h.HorarioId AND t.FechaHoraInicioUtc=x.Inicio;

    -- Validar explícitamente las condiciones de la importación antes de desactivar.
    IF EXISTS(SELECT 1 FROM @historia x
        LEFT JOIN dbo.Turno t ON t.TurnoId=x.Turno
        LEFT JOIN dbo.ProfesionalServicio ps ON ps.ProfesionalId=x.Profesional AND ps.ServicioId=x.Servicio
        WHERE t.TurnoId IS NULL OR ps.ServicioId IS NULL OR t.MotivoBloqueo IS NOT NULL
            OR x.Fin>=@ahora OR DATEADD(minute,30,x.Inicio)<>x.Fin)
        THROW 51010,N'El conjunto histórico no es válido.',1;

    -- 6. EXCEPCIÓN TEMPORAL Y EXCLUSIVA DEL SEED, NO ES UNA REGLA DEL MODELO.
    -- El cambio de estado del trigger es transaccional. No hay GO ni COMMIT
    -- entre DISABLE y ENABLE; no se escribe ninguna otra tabla en ese intervalo.
    BEGIN TRY
        ALTER TABLE dbo.Reserva DISABLE TRIGGER TR_Reserva_Registrar;
        SET @desactivado=1;
        INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,Estado,PrecioAcordado,FechaReservaUtc)
        SELECT Turno,Cliente,Servicio,'ATENDIDA',Precio,DATEADD(day,-2,Inicio) FROM @historia;
        UPDATE x SET Reserva=r.ReservaId FROM @historia x JOIN dbo.Reserva r ON r.TurnoId=x.Turno;
        -- El trigger está desactivado: registrar expresamente los tres eventos.
        INSERT dbo.HistorialEstadoReserva(ReservaId,Estado,CuentaId,FechaCambioUtc,Motivo)
        SELECT Reserva,'PENDIENTE',Cliente,DATEADD(day,-2,Inicio),N'Solicitud histórica ficticia del seed' FROM @historia;
        INSERT dbo.HistorialEstadoReserva(ReservaId,Estado,CuentaId,FechaCambioUtc,Motivo)
        SELECT Reserva,'CONFIRMADA',Prestador,DATEADD(day,-1,Inicio),N'Aceptación histórica ficticia del prestador' FROM @historia;
        INSERT dbo.HistorialEstadoReserva(ReservaId,Estado,CuentaId,FechaCambioUtc,Motivo)
        SELECT Reserva,'ATENDIDA',Prestador,Fin,N'Atención histórica ficticia finalizada' FROM @historia;
        INSERT dbo.Valoracion(ReservaId,Calificacion,Comentario,FechaValoracionUtc)
        SELECT Reserva,CASE WHEN N=2 THEN 4 ELSE 5 END,
            CASE N WHEN 1 THEN N'Buena atención y explicaciones claras.'
                   WHEN 2 THEN N'Resolvieron el diagnóstico de mi equipo.'
                   ELSE N'Muy buen servicio y atención puntual.' END,DATEADD(hour,2,Fin)
        FROM @historia;
        ALTER TABLE dbo.Reserva ENABLE TRIGGER TR_Reserva_Registrar;
        SET @desactivado=0;
    END TRY
    BEGIN CATCH
        -- Con XACT_ABORT la transacción puede quedar no confirmable (-1).
        -- Primero ROLLBACK: restaura datos y DDL, y permite ejecutar ENABLE.
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        ALTER TABLE dbo.Reserva ENABLE TRIGGER TR_Reserva_Registrar;
        SET @desactivado=0;
        THROW;
    END CATCH;

    -- A partir de aquí TR_Reserva_Registrar vuelve a funcionar normalmente.
    INSERT dbo.ReservaDomicilio(ReservaId,DireccionId)
    SELECT Reserva,@domicilioAna FROM @historia WHERE N=1;

    -- 7. Solicitudes futuras: pendiente, confirmada, cancelada y rechazada.
    -- También demostrar que otra persona ocupa el turno liberado al cancelar.
    DECLARE @futuros TABLE(N int PRIMARY KEY,Turno int,Reserva int NULL);
    INSERT @futuros(N,Turno)
    SELECT CONVERT(int,ROW_NUMBER() OVER(ORDER BY t.FechaHoraInicioUtc)),t.TurnoId
    FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
    JOIN @profesionales p ON p.Id=h.ProfesionalId AND p.N=1
    WHERE CONVERT(date,DATEADD(hour,-5,t.FechaHoraInicioUtc))=DATEADD(day,1,@hoy)
        AND CONVERT(time,DATEADD(hour,-5,t.FechaHoraInicioUtc))<'11:00';
    DECLARE @servicio int=(SELECT Id FROM @servicios WHERE N=1),@reserva int,@turno int;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=@ana;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=N'Solicitud de presentación';
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado)
    SELECT f.Turno,@ana,@servicio,s.Precio FROM @futuros f JOIN dbo.Servicio s ON s.ServicioId=@servicio;
    UPDATE f SET Reserva=r.ReservaId FROM @futuros f JOIN dbo.Reserva r ON r.TurnoId=f.Turno;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=@lucia;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=N'Aceptada por la prestadora';
    UPDATE r SET Estado='CONFIRMADA' FROM dbo.Reserva r JOIN @futuros f ON f.Reserva=r.ReservaId WHERE f.N=2;
    INSERT dbo.ReservaDomicilio(ReservaId,DireccionId) SELECT Reserva,@domicilioAna FROM @futuros WHERE N=2;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=@ana;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=N'Cliente cambió de planes';
    UPDATE r SET Estado='CANCELADA' FROM dbo.Reserva r JOIN @futuros f ON f.Reserva=r.ReservaId WHERE f.N=3;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=@lucia;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=N'Solicitud rechazada en el ejemplo';
    UPDATE r SET Estado='RECHAZADA' FROM dbo.Reserva r JOIN @futuros f ON f.Reserva=r.ReservaId WHERE f.N=4;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=@diego;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=N'Nueva solicitud sobre turno liberado';
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado)
    SELECT f.Turno,@diego,@servicio,s.Precio FROM @futuros f JOIN dbo.Servicio s ON s.ServicioId=@servicio WHERE f.N=3;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=NULL;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=NULL;

    -- 8. Tres pedidos: reservado, entregado y cancelado. Stock inicial 20.
    -- Se descuenta al reservar; solo el cancelado devuelve sus unidades.
    DECLARE @pedidos TABLE(N int PRIMARY KEY,NegocioN int,ProductoN int,Cantidad int,
        Cliente int,Clave uniqueidentifier,Id int NULL,Fecha datetime2);
    INSERT @pedidos(N,NegocioN,ProductoN,Cantidad,Cliente,Clave,Fecha) VALUES
        (1,1,1,2,@ana,'00600000-0000-4000-8000-000000000001',@ahora),
        (2,2,3,1,@diego,'00600000-0000-4000-8000-000000000002',DATEADD(day,-2,@ahora)),
        (3,3,5,1,@ana,'00600000-0000-4000-8000-000000000003',DATEADD(day,-2,@ahora));
    INSERT dbo.ReservaProducto(ClaveOperacion,ClienteId,NegocioId,FechaReservaUtc)
    SELECT p.Clave,p.Cliente,n.Id,p.Fecha FROM @pedidos p JOIN @negocios n ON n.N=p.NegocioN;
    UPDATE p SET Id=r.ReservaProductoId FROM @pedidos p JOIN dbo.ReservaProducto r ON r.ClaveOperacion=p.Clave;
    INSERT dbo.DetalleReservaProducto(ReservaProductoId,ProductoId,Cantidad,PrecioUnitario,StockDescontado)
    SELECT p.Id,x.Id,p.Cantidad,x.Precio,1 FROM @pedidos p JOIN @productos x ON x.N=p.ProductoN;
    UPDATE x SET StockDisponible=x.StockDisponible-p.Cantidad FROM dbo.Producto x WITH(UPDLOCK,HOLDLOCK)
        JOIN @productos m ON m.Id=x.ProductoId JOIN @pedidos p ON p.ProductoN=m.N;
    INSERT dbo.HistorialReservaProducto(ReservaProductoId,Estado,CuentaId,FechaUtc,Motivo)
    SELECT Id,'RESERVADA',Cliente,Fecha,N'Reserva automática con descuento de existencias' FROM @pedidos;
    UPDATE r SET Estado=CASE p.N WHEN 2 THEN 'ENTREGADA' ELSE 'CANCELADA' END
    FROM dbo.ReservaProducto r JOIN @pedidos p ON p.Id=r.ReservaProductoId WHERE p.N IN(2,3);
    INSERT dbo.HistorialReservaProducto(ReservaProductoId,Estado,CuentaId,FechaUtc,Motivo)
    SELECT p.Id,CASE p.N WHEN 2 THEN 'ENTREGADA' ELSE 'CANCELADA' END,
        CASE p.N WHEN 2 THEN n.Prestador ELSE p.Cliente END,DATEADD(hour,2,p.Fecha),
        CASE p.N WHEN 2 THEN N'Entrega ficticia en sede' ELSE N'Cancelación ficticia; stock restituido' END
    FROM @pedidos p JOIN @negocios n ON n.N=p.NegocioN WHERE p.N IN(2,3);
    UPDATE x SET StockDisponible=x.StockDisponible+p.Cantidad FROM dbo.Producto x WITH(UPDLOCK,HOLDLOCK)
        JOIN @productos m ON m.Id=x.ProductoId JOIN @pedidos p ON p.ProductoN=m.N WHERE p.N=3;

    -- 9. Pagos/eventos simulados. No se almacenan tarjetas ni se mueve dinero.
    DECLARE @pagos TABLE(N int PRIMARY KEY,Reserva int NULL,Pedido int NULL,Cliente int,Prestador int,
        Monto decimal(10,2),Fecha datetime2,Resultado varchar(11),Clave uniqueidentifier,Evento uniqueidentifier,Id int NULL);
    INSERT @pagos(N,Reserva,Pedido,Cliente,Prestador,Monto,Fecha,Resultado,Clave,Evento)
    SELECT 1,Reserva,NULL,Cliente,Prestador,Precio,DATEADD(hour,1,Fin),'APROBADO',
        '00610000-0000-4000-8000-000000000001','00620000-0000-4000-8000-000000000001'
    FROM @historia WHERE N=1;
    INSERT @pagos(N,Reserva,Pedido,Cliente,Prestador,Monto,Fecha,Resultado,Clave,Evento)
    SELECT 2,NULL,p.Id,p.Cliente,n.Prestador,x.Precio*p.Cantidad,DATEADD(minute,10,p.Fecha),'APROBADO',
        '00610000-0000-4000-8000-000000000002','00620000-0000-4000-8000-000000000002'
    FROM @pedidos p JOIN @productos x ON x.N=p.ProductoN JOIN @negocios n ON n.N=p.NegocioN WHERE p.N=2;
    INSERT @pagos(N,Reserva,Pedido,Cliente,Prestador,Monto,Fecha,Resultado,Clave,Evento)
    SELECT 3,NULL,p.Id,p.Cliente,n.Prestador,x.Precio*p.Cantidad,DATEADD(minute,10,p.Fecha),'APROBADO',
        '00610000-0000-4000-8000-000000000003','00620000-0000-4000-8000-000000000003'
    FROM @pedidos p JOIN @productos x ON x.N=p.ProductoN JOIN @negocios n ON n.N=p.NegocioN WHERE p.N=3;
    INSERT @pagos(N,Reserva,Pedido,Cliente,Prestador,Monto,Fecha,Resultado,Clave,Evento)
    SELECT 4,Reserva,NULL,Cliente,Prestador,Precio,DATEADD(hour,1,Fin),'RECHAZADO',
        '00610000-0000-4000-8000-000000000004','00620000-0000-4000-8000-000000000004'
    FROM @historia WHERE N=2;
    INSERT @pagos(N,Reserva,Pedido,Cliente,Prestador,Monto,Fecha,Resultado,Clave,Evento)
    SELECT 5,Reserva,NULL,Cliente,Prestador,Precio,DATEADD(hour,2,Fin),'APROBADO',
        '00610000-0000-4000-8000-000000000005','00620000-0000-4000-8000-000000000005'
    FROM @historia WHERE N=2;
    INSERT dbo.Pago(ReservaId,ReservaProductoId,Monto,MetodoPago,FechaPagoUtc,ClaveOperacion,Simulado)
    SELECT Reserva,Pedido,Monto,'YAPE',Fecha,Clave,1 FROM @pagos;
    UPDATE x SET Id=p.PagoId FROM @pagos x JOIN dbo.Pago p ON p.ClaveOperacion=x.Clave;
    UPDATE p SET Estado=x.Resultado,FechaEstadoUtc=DATEADD(second,10,x.Fecha),
        ReferenciaPasarela=CONCAT('SIM-SEED-',CONVERT(varchar(36),x.Evento))
    FROM dbo.Pago p JOIN @pagos x ON x.Id=p.PagoId;
    INSERT dbo.EventoPago(EventoId,PagoId,Resultado,CuentaId,FechaUtc)
    SELECT Evento,Id,Resultado,Cliente,DATEADD(second,10,Fecha) FROM @pagos;

    -- Comprobantes: numeración por emisor/serie bajo el mismo recurso que la API.
    -- Los RUC son ficticios con formato compatible; no hay envío a SUNAT.
    DECLARE @pago int,@ruc char(11),@razon nvarchar(150),@receptor nvarchar(150),@recurso nvarchar(255),@emision datetime2;
    SET @n=1;
    WHILE @n<=3
    BEGIN
        SELECT @pago=p.Id,@ruc=pr.Ruc,
            @razon=COALESCE(pr.RazonSocial,CONCAT_WS(N' ',c.Nombres,c.ApellidoPaterno,c.ApellidoMaterno)),
            @receptor=CONCAT_WS(N' ',cl.Nombres,cl.ApellidoPaterno,cl.ApellidoMaterno),@emision=DATEADD(minute,1,p.Fecha)
        FROM @pagos p JOIN dbo.Prestador pr ON pr.CuentaId=p.Prestador
        JOIN dbo.Cuenta c ON c.CuentaId=p.Prestador JOIN dbo.Cuenta cl ON cl.CuentaId=p.Cliente WHERE p.N=@n;
        SET @recurso=CONCAT(N'Comprobante:',@ruc,N':B006');
        EXEC @lock=sys.sp_getapplock @Resource=@recurso,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
        IF @lock<0 THROW 51010,N'No se pudo reservar la numeración del comprobante.',1;
        INSERT dbo.ComprobanteTributario(PagoId,Serie,Correlativo,EmisorRuc,EmisorRazonSocial,
            ReceptorTipoDocumento,ReceptorNumeroDocumento,ReceptorNombre,FechaEmisionUtc,Simulado)
        SELECT @pago,'B006',COALESCE(MAX(Correlativo),0)+1,@ruc,@razon,'DNI',
            CASE WHEN @n=2 THEN '00006202' ELSE '00006201' END,@receptor,@emision,1
        FROM dbo.ComprobanteTributario WITH(UPDLOCK,HOLDLOCK) WHERE EmisorRuc=@ruc AND Serie='B006';
        SET @n+=1;
    END;
    -- Reembolso total del pedido cancelado, posterior a la cancelación.
    UPDATE p SET Estado='REEMBOLSADO',FechaEstadoUtc=DATEADD(hour,3,r.Fecha)
    FROM dbo.Pago p JOIN @pagos x ON x.Id=p.PagoId AND x.N=3 JOIN @pedidos r ON r.Id=x.Pedido;
    INSERT dbo.Reembolso(PagoId,CuentaId,Monto,Motivo,FechaUtc)
    SELECT p.Id,p.Prestador,p.Monto,N'Reembolso ficticio completo tras cancelación del pedido',DATEADD(hour,3,r.Fecha)
    FROM @pagos p JOIN @pedidos r ON r.Id=p.Pedido WHERE p.N=3;

    -- 10. Verificaciones del conjunto antes de confirmar la transacción.
    IF EXISTS(SELECT 1 FROM sys.triggers WHERE object_id=OBJECT_ID(N'dbo.TR_Reserva_Registrar') AND is_disabled=1)
        THROW 51010,N'El trigger de reservas no quedó habilitado.',1;
    IF EXISTS(SELECT 1 FROM dbo.TurnosFueraDeHorario f JOIN dbo.Turno t ON t.TurnoId=f.TurnoId
        JOIN dbo.Horario h ON h.HorarioId=t.HorarioId JOIN @profesionales p ON p.Id=h.ProfesionalId)
        THROW 51010,N'El seed dejó turnos fuera de horario.',1;
    IF EXISTS(SELECT 1 FROM dbo.TurnosSolapados s JOIN dbo.Turno t ON t.TurnoId=s.TurnoId
        JOIN dbo.Horario h ON h.HorarioId=t.HorarioId JOIN @profesionales p ON p.Id=h.ProfesionalId)
        THROW 51010,N'El seed dejó turnos superpuestos.',1;
    IF (SELECT COUNT(*) FROM dbo.Valoracion v JOIN @historia h ON h.Reserva=v.ReservaId)<>3
        THROW 51010,N'Faltan valoraciones históricas.',1;
    IF EXISTS(SELECT 1 FROM @historia x WHERE
        (SELECT COUNT(*) FROM dbo.HistorialEstadoReserva h WHERE h.ReservaId=x.Reserva)<>3)
        THROW 51010,N'El historial pasado debe tener tres estados por reserva.',1;
    IF EXISTS(SELECT 1 FROM dbo.Producto p JOIN @productos x ON x.Id=p.ProductoId
        WHERE p.StockDisponible<>CASE x.N WHEN 1 THEN 18 WHEN 3 THEN 19 ELSE 20 END)
        THROW 51010,N'El inventario de presentación no coincide con sus pedidos.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
        JOIN @profesionales p ON p.Id=h.ProfesionalId WHERE t.FechaHoraInicioUtc>@ahora
        AND NOT EXISTS(SELECT 1 FROM dbo.Reserva r WHERE r.TurnoId=t.TurnoId AND r.Estado IN('PENDIENTE','CONFIRMADA','ATENDIDA')))
        THROW 51010,N'La presentación debe conservar turnos futuros libres.',1;
    EXEC sys.sp_addextendedproperty @name=N'ConectaServicios.SeedPresentacion.v1',@value=1;
    COMMIT TRANSACTION;

    SELECT c.Correo,c.Nombres,c.ApellidoPaterno FROM dbo.Cuenta c JOIN @cuentas x ON x.Id=c.CuentaId;
    SELECT N'Histórico' AS Tipo,Reserva,Inicio,Fin FROM @historia ORDER BY N;
    PRINT N'Seed aplicado: 7 cuentas, 3 negocios, 6 sedes, 6 servicios, 6 productos y 4 profesionales.';
    PRINT N'3 reservas históricas con valoraciones y disponibilidad futura para la demostración.';
    PRINT N'Pagos y comprobantes SIMULADOS, SIN VALIDEZ TRIBUTARIA. Trigger de reservas habilitado.';
END TRY
BEGIN CATCH
    -- ROLLBACK restaura también el estado previo del trigger en caso de fallo.
    IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
    IF @desactivado=1
        ALTER TABLE dbo.Reserva ENABLE TRIGGER TR_Reserva_Registrar;
    EXEC sys.sp_set_session_context @key=N'CuentaId',@value=NULL;
    EXEC sys.sp_set_session_context @key=N'Motivo',@value=NULL;
    THROW;
END CATCH;
