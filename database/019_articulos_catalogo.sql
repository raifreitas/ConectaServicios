:ON ERROR EXIT
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.ArticuloCatalogo', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ArticuloCatalogo (
        ArticuloId int IDENTITY CONSTRAINT PK_ArticuloCatalogo PRIMARY KEY,
        Nombre nvarchar(120) NOT NULL,
        Marca nvarchar(80) NOT NULL,
        Presentacion nvarchar(80) NOT NULL,
        CONSTRAINT UQ_ArticuloCatalogo_Identidad UNIQUE (Nombre, Marca, Presentacion)
    );
END;
IF COL_LENGTH(N'dbo.Producto', N'ArticuloId') IS NULL
    ALTER TABLE dbo.Producto ADD ArticuloId int NULL
        CONSTRAINT FK_Producto_ArticuloCatalogo REFERENCES dbo.ArticuloCatalogo(ArticuloId);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Producto') AND name=N'UX_Producto_ArticuloNegocio')
    CREATE UNIQUE INDEX UX_Producto_ArticuloNegocio ON dbo.Producto(ArticuloId, NegocioId) WHERE ArticuloId IS NOT NULL;
COMMIT;
