:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH('dbo.ReservaProducto','ModalidadEntrega') IS NULL
BEGIN
    ALTER TABLE dbo.ReservaProducto ADD ModalidadEntrega varchar(10) NULL,
        DireccionEntrega nvarchar(250) NULL,
        DireccionEntregaId int NULL,
        SedeRecojoId int NULL REFERENCES dbo.Sede(SedeId);
END;
GO
IF OBJECT_ID(N'dbo.CK_ReservaProducto_Entrega', N'C') IS NULL
BEGIN
    ALTER TABLE dbo.ReservaProducto ADD CONSTRAINT CK_ReservaProducto_Entrega CHECK
        ((ModalidadEntrega IS NULL AND DireccionEntrega IS NULL AND DireccionEntregaId IS NULL AND SedeRecojoId IS NULL)
        OR (ModalidadEntrega='DOMICILIO' AND DireccionEntrega IS NOT NULL AND DireccionEntregaId IS NOT NULL AND SedeRecojoId IS NULL)
        OR (ModalidadEntrega='RECOJO' AND DireccionEntrega IS NULL AND DireccionEntregaId IS NULL AND SedeRecojoId IS NOT NULL));
END;
COMMIT;
