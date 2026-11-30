SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.Imagen', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Imagen (
        ImagenId int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Tipo varchar(10) NOT NULL,
        EntidadId int NOT NULL,
        Mime varchar(10) NOT NULL,
        Contenido varbinary(max) NOT NULL,
        FechaUtc datetime2 NOT NULL CONSTRAINT DF_Imagen_Fecha DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_Imagen_Tipo CHECK (Tipo IN ('PRODUCTO','SERVICIO','CUENTA')),
        CONSTRAINT CK_Imagen_Mime CHECK (Mime IN ('image/jpeg','image/png','image/webp')),
        CONSTRAINT CK_Imagen_Tamano CHECK (DATALENGTH(Contenido) BETWEEN 1 AND 2097152),
        CONSTRAINT UQ_Imagen_Entidad UNIQUE (Tipo, EntidadId)
    );
END;
COMMIT TRANSACTION;
