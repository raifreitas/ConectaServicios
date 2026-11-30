:ON ERROR EXIT
-- Pruebas reversibles de las reglas que el modelo original dejaba sin proteger.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Demo' AND CONVERT(nvarchar(10),value)=N'1')
    THROW 51010, N'Seleccione la demo de ConectaServicios.', 1;

DECLARE @autor int = (SELECT CuentaId FROM dbo.Cuenta WHERE Correo=N'prestador.demo@conectaservicios.invalid');
DECLARE @negocio int = (SELECT NegocioId FROM dbo.Negocio WHERE PrestadorId=@autor AND NombreComercial=N'Centro Bienestar Iquitos');
DECLARE @servicio int = (SELECT ServicioId FROM dbo.Servicio WHERE NegocioId=@negocio AND Nombre=N'Consulta de fisioterapia');
DECLARE @turno int, @horario int, @inicio datetime2, @fin datetime2;
SELECT TOP (1) @turno=t.TurnoId, @inicio=t.FechaHoraInicioUtc, @fin=t.FechaHoraFinUtc, @horario=t.HorarioId
FROM dbo.Turno t JOIN dbo.Horario h ON h.HorarioId=t.HorarioId
JOIN dbo.Profesional p ON p.ProfesionalId=h.ProfesionalId
WHERE p.CuentaId=@autor AND p.NegocioId=@negocio AND t.FechaHoraInicioUtc>SYSUTCDATETIME() AND t.MotivoBloqueo IS NULL
    AND NOT EXISTS (SELECT 1 FROM dbo.Reserva r WHERE r.TurnoId=t.TurnoId)
ORDER BY t.FechaHoraInicioUtc;
IF @turno IS NULL OR @servicio IS NULL THROW 51010, N'Ejecute 003_demo.sql para preparar turnos de prueba.', 1;
DECLARE @ahora datetime2 = SYSUTCDATETIME(), @reserva int, @pago int, @direccion int;
BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    INSERT dbo.Direccion(DistritoId,Linea) VALUES ('160101',N'Sede secundaria de prueba');
    SET @direccion=SCOPE_IDENTITY();
    INSERT dbo.Sede(NegocioId,DireccionId,Nombre) VALUES (@negocio,@direccion,N'Sede de prueba');
    INSERT dbo.Profesional(NegocioId,Nombres,ApellidoPaterno) VALUES (@negocio,N'Prueba',N'Uno'),(@negocio,N'Prueba',N'Dos');
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    SET @reserva=SCOPE_IDENTITY();
    UPDATE dbo.Reserva SET Estado='CONFIRMADA' WHERE ReservaId=@reserva;
    IF (SELECT COUNT(*) FROM dbo.HistorialEstadoReserva WHERE ReservaId=@reserva)<>2
        OR NOT EXISTS (SELECT 1 FROM dbo.HistorialEstadoReserva WHERE ReservaId=@reserva AND Estado='PENDIENTE' AND CuentaId=@autor)
        OR NOT EXISTS (SELECT 1 FROM dbo.HistorialEstadoReserva WHERE ReservaId=@reserva AND Estado='CONFIRMADA')
        THROW 51010, N'El historial no refleja la creación y la confirmación.', 1;
    INSERT dbo.Pago(ReservaId,Monto,MetodoPago,Estado,FechaPagoUtc,FechaEstadoUtc)
        VALUES (@reserva,75,'TARJETA','RECHAZADO',@ahora,@ahora),(@reserva,75,'TARJETA','APROBADO',@ahora,@ahora);
    SELECT @pago=PagoId FROM dbo.Pago WHERE ReservaId=@reserva AND Estado='APROBADO';
    INSERT dbo.ComprobanteTributario(PagoId,Serie,Correlativo,EmisorRuc,EmisorRazonSocial,ReceptorTipoDocumento,ReceptorNumeroDocumento,ReceptorNombre)
        VALUES (@pago,'B991',1,'20000000001',N'Demo','DNI','00000001',N'Demo');
    IF NOT EXISTS (SELECT 1 FROM dbo.ComprobanteTributario WHERE PagoId=@pago AND TipoComprobante='BOLETA')
        THROW 51010, N'La serie B debe leerse como boleta.', 1;
    UPDATE dbo.ComprobanteTributario SET Serie='F991',ReceptorTipoDocumento='RUC',ReceptorNumeroDocumento='20000000001' WHERE PagoId=@pago;
    IF NOT EXISTS (SELECT 1 FROM dbo.ComprobanteTributario WHERE PagoId=@pago AND TipoComprobante='FACTURA')
        THROW 51010, N'La serie F debe leerse como factura.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.ReservaConModalidad WHERE ReservaId=@reserva AND Modalidad='EN_LOCAL')
        THROW 51010, N'La reserva debe iniciar en local.', 1;
    UPDATE dbo.Servicio SET AdmiteDomicilio=1 WHERE ServicioId=@servicio;
    INSERT dbo.Direccion(CuentaId,DistritoId,Linea) VALUES (@autor,'160101',N'Domicilio válido de prueba');
    SET @direccion=SCOPE_IDENTITY();
    INSERT dbo.ReservaDomicilio(ReservaId,DireccionId) VALUES (@reserva,@direccion);
    IF NOT EXISTS (SELECT 1 FROM dbo.ReservaConModalidad WHERE ReservaId=@reserva AND Modalidad='DOMICILIO' AND DireccionId=@direccion)
        THROW 51010, N'La vista debe recuperar la modalidad y la dirección.', 1;
ROLLBACK;
PRINT N'Correctos: sedes, profesionales, reserva, historial, reintento de cobro y comprobante aprobado.';

BEGIN TRY
    BEGIN TRANSACTION;
    INSERT dbo.Turno(HorarioId,FechaHoraInicioUtc,FechaHoraFinUtc) VALUES (@horario,DATEADD(minute,5,@inicio),@fin);
    THROW 51010, N'La prueba debía rechazar la operación: turno superpuesto.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (51001) THROW;
    PRINT N'Rechazo correcto: turno superpuesto.';
END CATCH;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    UPDATE dbo.Turno SET MotivoBloqueo=N'Prueba' WHERE TurnoId=@turno;
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    THROW 51010, N'La prueba debía rechazar la operación: reserva de turno bloqueado.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (51002) THROW;
    PRINT N'Rechazo correcto: reserva de turno bloqueado.';
END CATCH;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    UPDATE dbo.Servicio SET DuracionMinutos=40 WHERE ServicioId=@servicio;
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    THROW 51010, N'La prueba debía rechazar la operación: duración distinta.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (51002) THROW;
    PRINT N'Rechazo correcto: duración distinta.';
END CATCH;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    INSERT dbo.Direccion(CuentaId,DistritoId,Linea) VALUES (@autor,'160101',N'Domicilio de prueba');
    SET @direccion=SCOPE_IDENTITY();
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    INSERT dbo.ReservaDomicilio(ReservaId,DireccionId) VALUES (SCOPE_IDENTITY(),@direccion);
    THROW 51010, N'La prueba debía rechazar la operación: servicio sin atención a domicilio.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (51002) THROW;
    PRINT N'Rechazo correcto: servicio sin atención a domicilio.';
END CATCH;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    SET @reserva=SCOPE_IDENTITY();
    INSERT dbo.Pago(ReservaId,Monto,MetodoPago,Estado,FechaPagoUtc,FechaEstadoUtc) VALUES (@reserva,75,'TARJETA','RECHAZADO',@ahora,@ahora);
    SET @pago=SCOPE_IDENTITY();
    INSERT dbo.ComprobanteTributario(PagoId,Serie,Correlativo,EmisorRuc,EmisorRazonSocial,ReceptorTipoDocumento,ReceptorNumeroDocumento,ReceptorNombre)
        VALUES (@pago,'B991',1,'20000000001',N'Demo','DNI','00000001',N'Demo');
    THROW 51010, N'La prueba debía rechazar la operación: comprobante de un pago rechazado.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (51003) THROW;
    PRINT N'Rechazo correcto: comprobante de un pago rechazado.';
END CATCH;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM dbo.Cliente WHERE CuentaId=@autor) INSERT dbo.Cliente(CuentaId) VALUES (@autor);
    INSERT dbo.Reserva(TurnoId,ClienteId,ServicioId,PrecioAcordado) VALUES (@turno,@autor,@servicio,75);
    SET @reserva=SCOPE_IDENTITY();
    INSERT dbo.Pago(ReservaId,Monto,MetodoPago,Estado,FechaPagoUtc,FechaEstadoUtc)
        VALUES (@reserva,75,'TARJETA','APROBADO',@ahora,@ahora),(@reserva,75,'TARJETA','APROBADO',@ahora,@ahora);
    THROW 51010, N'La prueba debía rechazar la operación: dos aprobaciones de la misma reserva.', 1;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    IF ERROR_NUMBER() NOT IN (2601,2627) THROW;
    PRINT N'Rechazo correcto: dos aprobaciones de la misma reserva.';
END CATCH;
GO
