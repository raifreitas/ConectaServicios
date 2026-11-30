-- Datos ficticios para ampliar la presentación de ConectaServicios_Demo.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Negocio WHERE NegocioId=1 AND NombreComercial=N'Centro Bienestar Iquitos' AND Estado='ACTIVO')
    THROW 51005, N'No se encontró el negocio de demostración esperado.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Categoria WHERE Nombre=N'Accesorios de bienestar')
    INSERT dbo.Categoria (Nombre,Ambito) VALUES (N'Accesorios de bienestar','PRODUCTO');

DECLARE @categoriaProducto int=(SELECT CategoriaId FROM dbo.Categoria WHERE Nombre=N'Accesorios de bienestar' AND Ambito IN ('PRODUCTO','AMBOS'));
IF @categoriaProducto IS NULL THROW 51005, N'La categoría de productos no es compatible.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Servicio WHERE NegocioId=1 AND Nombre=N'Evaluación postural')
    INSERT dbo.Servicio (NegocioId,CategoriaId,Nombre,Descripcion,DuracionMinutos,Precio,AdmiteDomicilio,Activo)
    VALUES (1,1,N'Evaluación postural',N'Revisión inicial de postura y hábitos de movimiento en el centro.',40,65.00,0,1);
IF NOT EXISTS (SELECT 1 FROM dbo.Servicio WHERE NegocioId=1 AND Nombre=N'Estiramiento guiado')
    INSERT dbo.Servicio (NegocioId,CategoriaId,Nombre,Descripcion,DuracionMinutos,Precio,AdmiteDomicilio,Activo)
    VALUES (1,1,N'Estiramiento guiado',N'Sesión de estiramientos suaves con acompañamiento profesional.',30,45.00,0,1);
IF NOT EXISTS (SELECT 1 FROM dbo.Servicio WHERE NegocioId=1 AND Nombre=N'Masaje de relajación')
    INSERT dbo.Servicio (NegocioId,CategoriaId,Nombre,Descripcion,DuracionMinutos,Precio,AdmiteDomicilio,Activo)
    VALUES (1,1,N'Masaje de relajación',N'Sesión de bienestar en el local para aliviar la tensión cotidiana.',45,80.00,0,1);

IF NOT EXISTS (SELECT 1 FROM dbo.Producto WHERE NegocioId=1 AND Nombre=N'Banda elástica de resistencia')
    INSERT dbo.Producto (NegocioId,CategoriaId,Nombre,Descripcion,Precio,ControlaStock,StockDisponible,Activo)
    VALUES (1,@categoriaProducto,N'Banda elástica de resistencia',N'Banda ligera para ejercicios de movilidad y fuerza.',28.00,1,15,1);
IF NOT EXISTS (SELECT 1 FROM dbo.Producto WHERE NegocioId=1 AND Nombre=N'Rodillo de masaje muscular')
    INSERT dbo.Producto (NegocioId,CategoriaId,Nombre,Descripcion,Precio,ControlaStock,StockDisponible,Activo)
    VALUES (1,@categoriaProducto,N'Rodillo de masaje muscular',N'Rodillo de espuma para rutinas de recuperación y movilidad.',59.00,1,12,1);
IF NOT EXISTS (SELECT 1 FROM dbo.Producto WHERE NegocioId=1 AND Nombre=N'Pelota de movilidad')
    INSERT dbo.Producto (NegocioId,CategoriaId,Nombre,Descripcion,Precio,ControlaStock,StockDisponible,Activo)
    VALUES (1,@categoriaProducto,N'Pelota de movilidad',N'Pelota compacta para ejercicios suaves de movilidad.',22.00,1,20,1);

COMMIT TRANSACTION;
