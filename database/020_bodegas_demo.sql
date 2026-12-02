:ON ERROR EXIT
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

-- Negocios, ubicaciones aproximadas, existencias y precios ficticios para la demo.
IF NOT EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'ConectaServicios.Demo' AND TRY_CONVERT(int,value)=1)
    THROW 51020, N'Este catálogo solo se puede cargar en una base de demostración.', 1;

DECLARE @Bodegas TABLE (Numero int PRIMARY KEY, Nombre nvarchar(120) UNIQUE, Zona nvarchar(30),
    Latitud decimal(9,6), Longitud decimal(9,6), Correo nvarchar(254), CuentaId int, NegocioId int);
INSERT @Bodegas (Numero,Nombre,Zona,Latitud,Longitud) VALUES
    (1, N'Bodega Brisa del Itaya — Demo', N'Centro', -3.749510, -73.245040),
    (2, N'Bodega La Esquina del Cedro — Demo', N'Centro', -3.750210, -73.244410),
    (3, N'Bodega El Farol de Napo — Demo', N'Centro', -3.747910, -73.246150),
    (4, N'Bodega Canasta del Malecón — Demo', N'Centro', -3.748640, -73.243420),
    (5, N'Bodega El Rincón del Aguaje — Demo', N'Centro', -3.751810, -73.245800),
    (6, N'Bodega Casa del Cacao — Demo', N'Centro', -3.753280, -73.246120),
    (7, N'Bodega La Garza Blanca — Demo', N'Norte', -3.735400, -73.248860),
    (8, N'Bodega La Ruta del Tucán — Demo', N'Norte', -3.737140, -73.249610),
    (9, N'Bodega El Baúl Verde — Demo', N'Norte', -3.738520, -73.247960),
    (10, N'Bodega La Ceiba Dorada — Demo', N'Norte', -3.739840, -73.251760),
    (11, N'Bodega Buen Día Amazónico — Demo', N'Norte', -3.741260, -73.246560),
    (12, N'Bodega El Puente de Madera — Demo', N'Norte', -3.742600, -73.253250),
    (13, N'Bodega Canasta Primavera — Demo', N'Oeste', -3.745620, -73.251080),
    (14, N'Bodega La Orquídea Naranja — Demo', N'Oeste', -3.747580, -73.257400),
    (15, N'Bodega El Sendero de Guayabas — Demo', N'Oeste', -3.749320, -73.261250),
    (16, N'Bodega Sol de Sachachorro — Demo', N'Oeste', -3.752340, -73.255480),
    (17, N'Bodega El Colibrí de la Cuadra — Demo', N'Oeste', -3.753770, -73.259630),
    (18, N'Bodega El Árbol de Pan — Demo', N'Oeste', -3.755210, -73.262120),
    (19, N'Bodega La Percha del Río — Demo', N'Sur', -3.755030, -73.247030),
    (20, N'Bodega El Canasto de Pijuayo — Demo', N'Sur', -3.757330, -73.249330),
    (21, N'Bodega La Ventana de Barro — Demo', N'Sur', -3.758520, -73.252310),
    (22, N'Bodega Despensa Las Palmeras — Demo', N'Sur', -3.760470, -73.253820),
    (23, N'Bodega El Nido del Martín Pescador — Demo', N'Sur', -3.762390, -73.256470),
    (24, N'Bodega Flor de Lupuna — Demo', N'Sur', -3.763670, -73.258480),
    (25, N'Bodega La Bolsa de Achiote — Demo', N'Suroeste', -3.757360, -73.254070),
    (26, N'Bodega Mercadito La Yarina — Demo', N'Suroeste', -3.758730, -73.257790),
    (27, N'Bodega La Esquina de Camu Camu — Demo', N'Suroeste', -3.760210, -73.261920),
    (28, N'Bodega Despensa La Luciérnaga — Demo', N'Suroeste', -3.762830, -73.262890),
    (29, N'Bodega El Cajón de Guabas — Demo', N'Suroeste', -3.764580, -73.261430),
    (30, N'Bodega Ronda del Shiringal — Demo', N'Suroeste', -3.765480, -73.258570);
UPDATE @Bodegas SET Correo=CONCAT(N'bodega.demo.',Numero,N'@conectaservicios.invalid');

DECLARE @Articulos TABLE (Numero int PRIMARY KEY, Categoria nvarchar(80), Nombre nvarchar(120),
    Marca nvarchar(80), Presentacion nvarchar(80), PrecioBase decimal(10,2), ArticuloId int, CategoriaId int);
INSERT @Articulos (Numero,Categoria,Nombre,Marca,Presentacion,PrecioBase) VALUES
    (1, N'Bebidas', N'Agua personal sin gas', N'San Luis', N'625 ml', 1.80),
    (2, N'Bebidas', N'Agua familiar sin gas', N'San Luis', N'2.5 L', 4.90),
    (3, N'Bebidas', N'Gaseosa personal cola', N'Coca-Cola', N'500 ml', 3.10),
    (4, N'Abarrotes', N'Arroz blanco', N'Costeño', N'Bolsa 1 kg', 5.50),
    (5, N'Abarrotes', N'Azúcar rubia', N'Bodega demo', N'A granel 1 kg', 4.10),
    (6, N'Abarrotes', N'Aceite vegetal', N'Primor', N'1 L', 9.70),
    (7, N'Abarrotes', N'Tallarines', N'Don Vittorio', N'Paquete 500 g', 4.60),
    (8, N'Abarrotes', N'Lentejas', N'Bodega demo', N'Bolsa 500 g', 4.80),
    (9, N'Abarrotes', N'Leche evaporada', N'Gloria', N'Lata 390 g', 5.10),
    (10, N'Abarrotes', N'Huevos', N'Bodega demo', N'6 unidades', 5.30),
    (11, N'Abarrotes', N'Pan francés', N'Bodega demo', N'Bolsa 5 unidades', 2.80),
    (12, N'Abarrotes', N'Atún en trozos', N'Florida', N'Lata 170 g', 6.40),
    (13, N'Abarrotes', N'Sal de mesa', N'Marina', N'Bolsa 1 kg', 2.30),
    (14, N'Abarrotes', N'Caldo de gallina', N'Maggi', N'2 cubitos', 1.40),
    (15, N'Golosinas', N'Galletas de vainilla', N'Field', N'Paquete personal', 1.60),
    (16, N'Golosinas', N'Papas fritas', N'Lay''s', N'Bolsa personal', 2.60),
    (17, N'Golosinas', N'Chocolate con leche', N'Sublime', N'Barra personal', 2.20),
    (18, N'Bebidas', N'Café instantáneo', N'Nescafé', N'Sobre', 1.90),
    (19, N'Bebidas', N'Infusión de manzanilla', N'Bodega demo', N'Caja 10 sobres', 4.50),
    (20, N'Limpieza', N'Detergente en polvo', N'Ariel', N'Bolsa 500 g', 8.20),
    (21, N'Limpieza', N'Jabón de lavar', N'Bolívar', N'Barra 190 g', 3.20),
    (22, N'Limpieza', N'Lejía', N'Clorox', N'Botella 500 ml', 3.80),
    (23, N'Aseo', N'Papel higiénico', N'Suave', N'2 rollos', 3.50),
    (24, N'Aseo', N'Jabón de tocador', N'Dove', N'Barra 90 g', 5.10),
    (25, N'Aseo', N'Champú', N'Sedal', N'2 sachets', 2.30),
    (26, N'Aseo', N'Pasta dental', N'Colgate', N'Tubo 75 ml', 7.70),
    (27, N'Abarrotes', N'Arroz integral', N'Bodega demo', N'Bolsa 1 kg', 7.80),
    (28, N'Abarrotes', N'Frijol canario', N'Bodega demo', N'Bolsa 500 g', 5.70),
    (29, N'Bebidas', N'Gaseosa de naranja', N'Fanta', N'1.5 L', 5.40),
    (30, N'Bebidas', N'Agua personal con gas', N'San Mateo', N'600 ml', 2.20),
    (31, N'Golosinas', N'Galletas saladas', N'Field', N'Paquete personal', 1.50),
    (32, N'Limpieza', N'Detergente en sobre', N'Ace', N'Sobre 150 g', 2.60);

BEGIN TRANSACTION;
DECLARE @bloqueo int;
EXEC @bloqueo=sys.sp_getapplock @Resource=N'ConectaServicios.BodegasDemo.v1',
    @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000;
IF @bloqueo<0 THROW 51020, N'Otra sesión está cargando las bodegas de demostración.', 1;

-- Las cuentas son ficticias, con contraseña exclusiva de este seed: BodegasDemo2026!
INSERT dbo.Cuenta (Correo,ContrasenaHash,Nombres,ApellidoPaterno)
SELECT b.Correo,'AQAAAAIAAYagAAAAEPQszyXxf2+Gr7E+qxyeAaA91ly766kjg9OMjxkajkVBf0L3hMcCBWGrM2KT/857dA==',
       CONCAT(N'Bodega ',b.Numero),N'Demostración'
FROM @Bodegas b WHERE NOT EXISTS (SELECT 1 FROM dbo.Cuenta c WHERE c.Correo=b.Correo);
UPDATE b SET CuentaId=c.CuentaId FROM @Bodegas b JOIN dbo.Cuenta c ON c.Correo=b.Correo;
IF EXISTS (SELECT 1 FROM @Bodegas b JOIN dbo.Cuenta c ON c.CuentaId=b.CuentaId
    WHERE c.Nombres<>CONCAT(N'Bodega ',b.Numero) OR c.ApellidoPaterno<>N'Demostración')
    THROW 51020, N'Hay una cuenta que usa un correo reservado del catálogo demo.', 1;

INSERT dbo.Cliente (CuentaId)
SELECT b.CuentaId FROM @Bodegas b WHERE NOT EXISTS (SELECT 1 FROM dbo.Cliente c WHERE c.CuentaId=b.CuentaId);
INSERT dbo.Prestador (CuentaId,TipoPrestador,TipoDocumento,NumeroDocumento,EstadoSolicitud)
SELECT b.CuentaId,'INDEPENDIENTE','DNI',CONVERT(varchar(8),97020000+b.Numero),'APROBADO'
FROM @Bodegas b WHERE NOT EXISTS (SELECT 1 FROM dbo.Prestador p WHERE p.CuentaId=b.CuentaId);

IF EXISTS (SELECT 1 FROM @Bodegas b JOIN dbo.Negocio n ON n.NombreComercial=b.Nombre WHERE n.PrestadorId<>b.CuentaId)
    THROW 51020, N'Hay un negocio ajeno que usa un nombre reservado del catálogo demo.', 1;
INSERT dbo.Negocio (PrestadorId,NombreComercial,Descripcion)
SELECT b.CuentaId,b.Nombre,CONCAT(N'Bodega ficticia de Iquitos, sector ',LOWER(b.Zona),N'. Catálogo referencial de abarrotes, bebidas y aseo.')
FROM @Bodegas b WHERE NOT EXISTS (SELECT 1 FROM dbo.Negocio n WHERE n.PrestadorId=b.CuentaId AND n.NombreComercial=b.Nombre);
UPDATE b SET NegocioId=n.NegocioId FROM @Bodegas b
JOIN dbo.Negocio n ON n.PrestadorId=b.CuentaId AND n.NombreComercial=b.Nombre;

DECLARE @Sedes TABLE (NegocioId int PRIMARY KEY, Linea nvarchar(200), Latitud decimal(9,6), Longitud decimal(9,6));
INSERT @Sedes
SELECT b.NegocioId, CONCAT(N'Punto demo ',b.Numero,N' · ',b.Zona),b.Latitud,b.Longitud FROM @Bodegas b
WHERE NOT EXISTS (SELECT 1 FROM dbo.Sede s WHERE s.NegocioId=b.NegocioId AND s.Nombre=N'Local de demostración');
DECLARE @Direcciones TABLE (DireccionId int, Linea nvarchar(200));
INSERT dbo.Direccion (DistritoId,Linea,Referencia,Latitud,Longitud)
OUTPUT inserted.DireccionId, inserted.Linea INTO @Direcciones
SELECT '160101',s.Linea,N'Ubicación ficticia para probar la comparación.',s.Latitud,s.Longitud FROM @Sedes s;
INSERT dbo.Sede (NegocioId,DireccionId,Nombre,EsPrincipal,Activa)
SELECT s.NegocioId,d.DireccionId,N'Local de demostración',1,1
FROM @Sedes s JOIN @Direcciones d ON d.Linea=s.Linea;

INSERT dbo.Categoria (Nombre,Ambito)
SELECT c.Nombre,'PRODUCTO'
FROM (SELECT DISTINCT CONCAT(Categoria,N' · Bodegas demo') AS Nombre FROM @Articulos) c
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categoria x WHERE x.Nombre=c.Nombre);
UPDATE a SET CategoriaId=c.CategoriaId
FROM @Articulos a JOIN dbo.Categoria c ON c.Nombre=CONCAT(a.Categoria,N' · Bodegas demo') AND c.Ambito IN ('PRODUCTO','AMBOS');

INSERT dbo.ArticuloCatalogo (Nombre,Marca,Presentacion)
SELECT a.Nombre,a.Marca,a.Presentacion FROM @Articulos a
WHERE NOT EXISTS (SELECT 1 FROM dbo.ArticuloCatalogo x WHERE x.Nombre=a.Nombre AND x.Marca=a.Marca AND x.Presentacion=a.Presentacion);
UPDATE a SET ArticuloId=x.ArticuloId FROM @Articulos a JOIN dbo.ArticuloCatalogo x
ON x.Nombre=a.Nombre AND x.Marca=a.Marca AND x.Presentacion=a.Presentacion;

INSERT dbo.Producto (NegocioId,CategoriaId,ArticuloId,Nombre,Descripcion,Precio,ControlaStock,StockDisponible,Activo)
SELECT b.NegocioId,a.CategoriaId,a.ArticuloId,CONCAT(a.Nombre,N' ',a.Marca,N' ',a.Presentacion),
       CONCAT(N'Oferta de demostración. ',a.Marca,N' · ',a.Presentacion,N'.'),
       CONVERT(decimal(10,2),a.PrecioBase*(83+((b.Numero*17+a.Numero*11)%37))/100.0),
       1,6+((b.Numero*13+a.Numero*7)%39),1
FROM @Bodegas b CROSS JOIN @Articulos a
WHERE (a.Numero<=26 OR (b.Numero+a.Numero)%3<>0)
  AND NOT EXISTS (SELECT 1 FROM dbo.Producto p WHERE p.NegocioId=b.NegocioId AND p.ArticuloId=a.ArticuloId);
DECLARE @OfertasNuevas int=@@ROWCOUNT;

IF (SELECT COUNT(*) FROM @Bodegas)<>30 OR EXISTS (
    SELECT 1 FROM @Bodegas b WHERE (SELECT COUNT(*) FROM dbo.Producto p JOIN @Articulos a ON a.ArticuloId=p.ArticuloId
        WHERE p.NegocioId=b.NegocioId) < 20)
    THROW 51020, N'El catálogo no cumple la cantidad de bodegas y ofertas previstas.', 1;

COMMIT;
SELECT (SELECT COUNT(*) FROM @Bodegas) AS Bodegas, (SELECT COUNT(*) FROM @Articulos) AS Articulos,
       @OfertasNuevas AS OfertasInsertadas;
