:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.NotificacionCompra',N'U') IS NULL
BEGIN
 CREATE TABLE dbo.NotificacionCompra(
  NotificacionId int IDENTITY PRIMARY KEY,
  PagoId int NOT NULL REFERENCES dbo.Pago(PagoId),
  CuentaId int NOT NULL REFERENCES dbo.Cuenta(CuentaId),
  Titulo nvarchar(120) NOT NULL,
  Mensaje nvarchar(400) NOT NULL,
  FechaUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
  Leida bit NOT NULL DEFAULT 0,
  CorreoEnviadoUtc datetime2 NULL,
  UNIQUE(PagoId,CuentaId)
 );
 CREATE INDEX IX_NotificacionCompra_Cuenta ON dbo.NotificacionCompra(CuentaId,FechaUtc DESC);
END;
COMMIT;
