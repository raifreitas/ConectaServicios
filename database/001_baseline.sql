:ON ERROR EXIT
-- Ejecutar con sqlcmd -b -d NOMBRE sobre una base de usuario vacía.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_ID() <= 4 OR EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
    THROW 51000, N'La instalación inicial requiere una base de usuario vacía. Para actualizar use 002_integridad.sql.', 1;
BEGIN TRANSACTION;
GO
CREATE TABLE dbo.Administrador
( 
	CuentaId             int  NOT NULL ,
	FechaAsignacionUtc   DATETIME2  NOT NULL 
	CONSTRAINT DF_Administrador_FechaAsignacionUtc
		 DEFAULT  SYSUTCDATETIME()
)
GO

ALTER TABLE dbo.Administrador
	ADD CONSTRAINT PK_Administrador PRIMARY KEY  NONCLUSTERED (CuentaId ASC)
GO

CREATE TABLE dbo.Categoria
( 
	CategoriaId          int IDENTITY ( 1,1 ) ,
	Nombre               nvarchar(80)  NOT NULL ,
	Ambito               varchar(8)  NOT NULL 
	CONSTRAINT DF_Categoria_Ambito
		 DEFAULT  'AMBOS',
	CONSTRAINT  CK_Categoria_Ambito
		CHECK  ( Ambito IN ('SERVICIO' , 'PRODUCTO' , 'AMBOS') ) 
)
GO

ALTER TABLE dbo.Categoria
	ADD CONSTRAINT PK_Categoria PRIMARY KEY  NONCLUSTERED (CategoriaId ASC)
GO

ALTER TABLE dbo.Categoria
	ADD CONSTRAINT UQ_Categoria_Nombre UNIQUE (Nombre  ASC)
GO

CREATE TABLE dbo.Cliente
( 
	CuentaId             int  NOT NULL ,
	DireccionPredeterminadaId int  NULL ,
	FechaAltaUtc         DATETIME2  NOT NULL 
	CONSTRAINT DF_Cliente_FechaAltaUtc
		 DEFAULT  SYSUTCDATETIME()
)
GO

ALTER TABLE dbo.Cliente
	ADD CONSTRAINT PK_Cliente PRIMARY KEY  NONCLUSTERED (CuentaId ASC)
GO

CREATE TABLE dbo.ComprobanteTributario
( 
	ComprobanteId        int IDENTITY ( 1,1 ) ,
	PagoId               int  NOT NULL ,
	TipoComprobante      varchar(7)  NOT NULL ,
	Serie                char(4)  NOT NULL ,
	Correlativo          int  NOT NULL ,
	EmisorRuc            char(11)  NOT NULL ,
	EmisorRazonSocial    nvarchar(150)  NOT NULL ,
	ReceptorTipoDocumento varchar(9)  NOT NULL ,
	ReceptorNumeroDocumento varchar(12)  NOT NULL ,
	ReceptorNombre       nvarchar(150)  NOT NULL ,
	FechaEmisionUtc      DATETIME2  NOT NULL 
	CONSTRAINT DF_Comprobante_FechaEmisionUtc
		 DEFAULT  SYSUTCDATETIME(),
	CONSTRAINT  CK_Comprobante_Tipo
		CHECK  ( TipoComprobante IN ('BOLETA' , 'FACTURA') ) ,
	CONSTRAINT  CK_Comprobante_Serie
		CHECK  ( ( TipoComprobante =    'BOLETA' AND Serie LIKE 'B[0-9][0-9][0-9]'    ) OR ( TipoComprobante =    'FACTURA' AND Serie LIKE 'F[0-9][0-9][0-9]'    ) ) ,
	CONSTRAINT  CK_Comprobante_Correlativo
		CHECK  ( Correlativo BETWEEN 1 AND 99999999 ) ,
	CONSTRAINT  CK_Comprobante_EmisorRuc
		CHECK  ( EmisorRuc LIKE '[12][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'    ) ,
	CONSTRAINT  CK_Comprobante_ReceptorTipo
		CHECK  ( ReceptorTipoDocumento IN ('DNI' , 'CE' , 'PASAPORTE' , 'RUC') ) ,
	CONSTRAINT  CK_Comprobante_Factura
		CHECK  ( TipoComprobante =    'BOLETA' OR ReceptorTipoDocumento =    'RUC' ) 
)
GO

ALTER TABLE dbo.ComprobanteTributario
	ADD CONSTRAINT PK_ComprobanteTributario PRIMARY KEY  NONCLUSTERED (ComprobanteId ASC)
GO

ALTER TABLE dbo.ComprobanteTributario
	ADD CONSTRAINT UQ_ComprobanteTributario_Pago UNIQUE (PagoId  ASC)
GO

ALTER TABLE dbo.ComprobanteTributario
	ADD CONSTRAINT UQ_ComprobanteTributario_Numero UNIQUE (EmisorRuc  ASC,TipoComprobante  ASC,Serie  ASC,Correlativo  ASC)
GO

CREATE TABLE dbo.Cuenta
( 
	CuentaId             int IDENTITY ( 1,1 ) ,
	Correo               nvarchar(254)  NOT NULL ,
	ContrasenaHash       varchar(255)  NOT NULL ,
	Nombres              nvarchar(100)  NOT NULL ,
	ApellidoPaterno      nvarchar(60)  NOT NULL ,
	ApellidoMaterno      nvarchar(60)  NULL ,
	Telefono             varchar(16)  NULL ,
	FechaRegistroUtc     DATETIME2  NOT NULL 
	CONSTRAINT DF_Cuenta_FechaRegistroUtc
		 DEFAULT  SYSUTCDATETIME(),
	Estado               varchar(10)  NOT NULL 
	CONSTRAINT DF_Cuenta_Estado
		 DEFAULT  'ACTIVA',
	CONSTRAINT  CK_Cuenta_Correo
		CHECK  ( Correo LIKE N'_%@_%._%'    ) ,
	CONSTRAINT  CK_Cuenta_Telefono
		CHECK  ( Telefono NOT LIKE '%[^0-9+]%'    AND  LEN( Telefono ) >=    6 ) ,
	CONSTRAINT  CK_Cuenta_Estado
		CHECK  ( Estado IN ('ACTIVA' , 'SUSPENDIDA' , 'BAJA') ) 
)
GO

ALTER TABLE dbo.Cuenta
	ADD CONSTRAINT PK_Cuenta PRIMARY KEY  NONCLUSTERED (CuentaId ASC)
GO

ALTER TABLE dbo.Cuenta
	ADD CONSTRAINT UQ_Cuenta_Correo UNIQUE (Correo  ASC)
GO

CREATE TABLE dbo.Departamento
( 
	DepartamentoId       char(2)  NOT NULL ,
	Nombre               nvarchar(60)  NOT NULL ,
	CONSTRAINT  CK_Departamento_Id
		CHECK  ( DepartamentoId LIKE '[0-9][0-9]'    ) 
)
GO

ALTER TABLE dbo.Departamento
	ADD CONSTRAINT PK_Departamento PRIMARY KEY  NONCLUSTERED (DepartamentoId ASC)
GO

ALTER TABLE dbo.Departamento
	ADD CONSTRAINT UQ_Departamento_Nombre UNIQUE (Nombre  ASC)
GO

CREATE TABLE dbo.Direccion
( 
	DireccionId          int IDENTITY ( 1,1 ) ,
	CuentaId             int  NULL ,
	DistritoId           char(6)  NOT NULL ,
	Linea                nvarchar(200)  NOT NULL ,
	Referencia           nvarchar(200)  NULL ,
	Latitud              decimal(9,6)  NULL ,
	Longitud             decimal(9,6)  NULL ,
	FechaRegistroUtc     DATETIME2  NOT NULL 
	CONSTRAINT DF_Direccion_FechaRegistroUtc
		 DEFAULT  SYSUTCDATETIME(),
	CONSTRAINT  CK_Direccion_Latitud
		CHECK  ( Latitud BETWEEN -90 AND 90 ) ,
	CONSTRAINT  CK_Direccion_Longitud
		CHECK  ( Longitud BETWEEN -180 AND 180 ) ,
	CONSTRAINT  CK_Direccion_Coordenadas
		CHECK  ( ( Latitud IS NULL AND Longitud IS NULL ) OR ( Latitud IS NOT NULL AND Longitud IS NOT NULL ) ) 
)
GO

ALTER TABLE dbo.Direccion
	ADD CONSTRAINT PK_Direccion PRIMARY KEY  CLUSTERED (DireccionId ASC)
GO

CREATE TABLE dbo.Distrito
( 
	DistritoId           char(6)  NOT NULL ,
	ProvinciaId          char(4)  NOT NULL ,
	Nombre               nvarchar(60)  NOT NULL ,
	CONSTRAINT  CK_Distrito_Id
		CHECK  ( DistritoId LIKE '[0-9][0-9][0-9][0-9][0-9][0-9]'    AND  left(DistritoId, 4) =    ProvinciaId ) 
)
GO

ALTER TABLE dbo.Distrito
	ADD CONSTRAINT PK_Distrito PRIMARY KEY  NONCLUSTERED (DistritoId ASC)
GO

ALTER TABLE dbo.Distrito
	ADD CONSTRAINT UQ_Distrito_Provincia_Nombre UNIQUE (ProvinciaId  ASC,Nombre  ASC)
GO

CREATE TABLE dbo.EstadoReserva
( 
	Codigo               varchar(12)  NOT NULL ,
	Descripcion          nvarchar(100)  NOT NULL ,
	EsFinal              bit  NOT NULL 
	CONSTRAINT DF_EstadoReserva_EsFinal
		 DEFAULT  0
)
GO

ALTER TABLE dbo.EstadoReserva
	ADD CONSTRAINT PK_EstadoReserva PRIMARY KEY  NONCLUSTERED (Codigo ASC)
GO

CREATE TABLE dbo.HistorialEstadoReserva
( 
	HistorialId          int IDENTITY ( 1,1 ) ,
	ReservaId            int  NOT NULL ,
	Estado               varchar(12)  NOT NULL ,
	CuentaId             int  NULL ,
	FechaCambioUtc       DATETIME2  NOT NULL 
	CONSTRAINT DF_HistorialEstadoReserva_Fecha
		 DEFAULT  SYSUTCDATETIME(),
	Motivo               nvarchar(200)  NULL 
)
GO

ALTER TABLE dbo.HistorialEstadoReserva
	ADD CONSTRAINT PK_HistorialEstadoReserva PRIMARY KEY  NONCLUSTERED (HistorialId ASC)
GO

CREATE INDEX IX_HistorialEstadoReserva_Reserva ON dbo.HistorialEstadoReserva
( 
	ReservaId             ASC,
	FechaCambioUtc        ASC
)
GO

CREATE TABLE dbo.Horario
( 
	HorarioId            int IDENTITY ( 1,1 ) ,
	ProfesionalId        int  NOT NULL ,
	SedeId               int  NOT NULL ,
	DiaSemana            tinyint  NOT NULL ,
	HoraInicio           TIME  NOT NULL ,
	HoraFin              TIME  NOT NULL ,
	VigenciaDesde        DATE  NOT NULL ,
	VigenciaHasta        DATE  NULL ,
	CONSTRAINT  CK_Horario_DiaSemana
		CHECK  ( DiaSemana BETWEEN 1 AND 7 ) ,
	CONSTRAINT  CK_Horario_Horas
		CHECK  ( HoraFin >    HoraInicio ) ,
	CONSTRAINT  CK_Horario_Vigencia
		CHECK  ( VigenciaHasta IS NULL OR VigenciaHasta >=    VigenciaDesde ) 
)
GO

ALTER TABLE dbo.Horario
	ADD CONSTRAINT PK_Horario PRIMARY KEY  CLUSTERED (HorarioId ASC)
GO

CREATE INDEX IX_Horario_Profesional ON dbo.Horario
( 
	ProfesionalId         ASC,
	DiaSemana             ASC
)
INCLUDE( VigenciaHasta,VigenciaDesde,HoraFin,HoraInicio,SedeId )
GO

CREATE TABLE dbo.Negocio
( 
	NegocioId            int IDENTITY ( 1,1 ) ,
	PrestadorId          int  NOT NULL ,
	NombreComercial      nvarchar(120)  NOT NULL ,
	Descripcion          nvarchar(500)  NULL ,
	FechaCreacionUtc     DATETIME2  NOT NULL 
	CONSTRAINT DF_Negocio_FechaCreacionUtc
		 DEFAULT  SYSUTCDATETIME(),
	Estado               varchar(10)  NOT NULL 
	CONSTRAINT DF_Negocio_Estado
		 DEFAULT  'ACTIVO',
	CONSTRAINT  CK_Negocio_Estado
		CHECK  ( Estado IN ('ACTIVO' , 'SUSPENDIDO' , 'CERRADO') ) 
)
GO

ALTER TABLE dbo.Negocio
	ADD CONSTRAINT PK_Negocio PRIMARY KEY  NONCLUSTERED (NegocioId ASC)
GO

ALTER TABLE dbo.Negocio
	ADD CONSTRAINT UQ_Negocio_Prestador_Nombre UNIQUE (PrestadorId  ASC,NombreComercial  ASC)
GO

CREATE TABLE dbo.Pago
( 
	PagoId               int IDENTITY ( 1,1 ) ,
	ReservaId            int  NOT NULL ,
	Monto                decimal(10,2)  NOT NULL ,
	MetodoPago           varchar(13)  NOT NULL ,
	ReferenciaPasarela   varchar(100)  NULL ,
	FechaPagoUtc         DATETIME2  NOT NULL 
	CONSTRAINT DF_Pago_FechaPagoUtc
		 DEFAULT  SYSUTCDATETIME(),
	Estado               varchar(11)  NOT NULL 
	CONSTRAINT DF_Pago_Estado
		 DEFAULT  'PENDIENTE',
	FechaEstadoUtc       DATETIME2  NULL ,
	CONSTRAINT  CK_Pago_Monto
		CHECK  ( Monto >    0 ) ,
	CONSTRAINT  CK_Pago_MetodoPago
		CHECK  ( MetodoPago IN ('TARJETA' , 'YAPE' , 'PLIN' , 'TRANSFERENCIA') ) ,
	CONSTRAINT  CK_Pago_Estado
		CHECK  ( Estado IN ('PENDIENTE' , 'APROBADO' , 'RECHAZADO' , 'REEMBOLSADO') ) ,
	CONSTRAINT  CK_Pago_FechaEstado
		CHECK  ( ( Estado =    'PENDIENTE' AND FechaEstadoUtc IS NULL ) OR ( Estado <>    'PENDIENTE' AND FechaEstadoUtc >=    FechaPagoUtc ) ) 
)
GO

ALTER TABLE dbo.Pago
	ADD CONSTRAINT PK_Pago PRIMARY KEY  NONCLUSTERED (PagoId ASC)
GO

ALTER TABLE dbo.Pago
	ADD CONSTRAINT UX_Pago_ReservaAprobado UNIQUE (ReservaId  ASC)
GO

CREATE INDEX IX_Pago_Reserva ON dbo.Pago
( 
	ReservaId             ASC
)
GO

CREATE TABLE dbo.Prestador
( 
	CuentaId             int  NOT NULL ,
	TipoPrestador        varchar(13)  NOT NULL ,
	TipoDocumento        varchar(9)  NULL ,
	NumeroDocumento      varchar(12)  NULL ,
	Ruc                  char(11)  NULL ,
	RazonSocial          nvarchar(150)  NULL ,
	FechaAltaUtc         DATETIME2  NOT NULL 
	CONSTRAINT DF_Prestador_FechaAltaUtc
		 DEFAULT  SYSUTCDATETIME(),
	CONSTRAINT  CK_Prestador_TipoPrestador
		CHECK  ( TipoPrestador IN ('INDEPENDIENTE' , 'EMPRESA') ) ,
	CONSTRAINT  CK_Prestador_TipoDocumento
		CHECK  ( TipoDocumento IN ('DNI' , 'CE' , 'PASAPORTE') ) ,
	CONSTRAINT  CK_Prestador_DocumentoCompleto
		CHECK  ( ( TipoDocumento IS NULL AND NumeroDocumento IS NULL ) OR ( TipoDocumento IS NOT NULL AND NumeroDocumento IS NOT NULL ) ) ,
	CONSTRAINT  CK_Prestador_Dni
		CHECK  ( TipoDocumento <>    'DNI' OR NumeroDocumento LIKE '[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'    ) ,
	CONSTRAINT  CK_Prestador_Ruc
		CHECK  ( Ruc LIKE '[12][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'    ) ,
	CONSTRAINT  CK_Prestador_SegunTipo
		CHECK  ( ( TipoPrestador =    'INDEPENDIENTE' AND TipoDocumento IS NOT NULL ) OR ( TipoPrestador =    'EMPRESA' AND Ruc IS NOT NULL AND RazonSocial IS NOT NULL ) ) 
)
GO

ALTER TABLE dbo.Prestador
	ADD CONSTRAINT PK_Prestador PRIMARY KEY  NONCLUSTERED (CuentaId ASC)
GO

ALTER TABLE dbo.Prestador
	ADD CONSTRAINT UX_Prestador_Ruc UNIQUE (Ruc  ASC)
GO

ALTER TABLE dbo.Prestador
	ADD CONSTRAINT UX_Prestador_Documento UNIQUE (TipoDocumento  ASC,NumeroDocumento  ASC)
GO

CREATE TABLE dbo.Producto
( 
	ProductoId           int IDENTITY ( 1,1 ) ,
	NegocioId            int  NOT NULL ,
	CategoriaId          int  NOT NULL ,
	Nombre               nvarchar(120)  NOT NULL ,
	Descripcion          nvarchar(500)  NULL ,
	Precio               decimal(10,2)  NOT NULL ,
	ControlaStock        bit  NOT NULL 
	CONSTRAINT DF_Producto_ControlaStock
		 DEFAULT  0,
	Activo               bit  NOT NULL 
	CONSTRAINT DF_Producto_Activo
		 DEFAULT  1,
	CONSTRAINT  CK_Producto_Precio
		CHECK  ( Precio >    0 ) 
)
GO

ALTER TABLE dbo.Producto
	ADD CONSTRAINT PK_Producto PRIMARY KEY  NONCLUSTERED (ProductoId ASC)
GO

ALTER TABLE dbo.Producto
	ADD CONSTRAINT UQ_Producto_Negocio_Nombre UNIQUE (NegocioId  ASC,Nombre  ASC)
GO

CREATE INDEX IX_Producto_Categoria ON dbo.Producto
( 
	CategoriaId           ASC
)
INCLUDE( Activo,Precio,NegocioId )
GO

CREATE TABLE dbo.Profesional
( 
	ProfesionalId        int IDENTITY ( 1,1 ) ,
	NegocioId            int  NOT NULL ,
	CuentaId             int  NULL ,
	Nombres              nvarchar(100)  NULL ,
	ApellidoPaterno      nvarchar(60)  NULL ,
	ApellidoMaterno      nvarchar(60)  NULL ,
	Activo               bit  NOT NULL 
	CONSTRAINT DF_Profesional_Activo
		 DEFAULT  1,
	CONSTRAINT  CK_Profesional_Nombre
		CHECK  ( ( CuentaId IS NOT NULL AND Nombres IS NULL AND ApellidoPaterno IS NULL AND ApellidoMaterno IS NULL ) OR ( CuentaId IS NULL AND Nombres IS NOT NULL AND ApellidoPaterno IS NOT NULL ) ) 
)
GO

ALTER TABLE dbo.Profesional
	ADD CONSTRAINT PK_Profesional PRIMARY KEY  CLUSTERED (ProfesionalId ASC)
GO

ALTER TABLE dbo.Profesional
	ADD CONSTRAINT UX_Profesional_Cuenta UNIQUE (NegocioId  ASC,CuentaId  ASC)
GO

CREATE TABLE dbo.ProfesionalServicio
( 
	ProfesionalId        int  NOT NULL ,
	ServicioId           int  NOT NULL 
)
GO

ALTER TABLE dbo.ProfesionalServicio
	ADD CONSTRAINT PK_ProfesionalServicio PRIMARY KEY  CLUSTERED (ProfesionalId ASC,ServicioId ASC)
GO

CREATE TABLE dbo.Provincia
( 
	ProvinciaId          char(4)  NOT NULL ,
	DepartamentoId       char(2)  NOT NULL ,
	Nombre               nvarchar(60)  NOT NULL ,
	CONSTRAINT  CK_Provincia_Id
		CHECK  ( ProvinciaId LIKE '[0-9][0-9][0-9][0-9]'    AND  left(ProvinciaId, 2) =    DepartamentoId ) 
)
GO

ALTER TABLE dbo.Provincia
	ADD CONSTRAINT PK_Provincia PRIMARY KEY  NONCLUSTERED (ProvinciaId ASC)
GO

ALTER TABLE dbo.Provincia
	ADD CONSTRAINT UQ_Provincia_Departamento_Nombre UNIQUE (DepartamentoId  ASC,Nombre  ASC)
GO

CREATE TABLE dbo.Reserva
( 
	ReservaId            int IDENTITY ( 1,1 ) ,
	TurnoId              int  NOT NULL ,
	ClienteId            int  NOT NULL ,
	ServicioId           int  NOT NULL ,
	DireccionId          int  NULL ,
	Modalidad            varchar(9)  NOT NULL 
	CONSTRAINT DF_Reserva_Modalidad
		 DEFAULT  'EN_LOCAL',
	PrecioAcordado       decimal(10,2)  NOT NULL ,
	FechaReservaUtc      DATETIME2  NOT NULL 
	CONSTRAINT DF_Reserva_FechaReservaUtc
		 DEFAULT  SYSUTCDATETIME(),
	Estado               varchar(12)  NOT NULL 
	CONSTRAINT DF_Reserva_Estado
		 DEFAULT  'PENDIENTE',
	Version              rowversion NOT NULL ,
	CONSTRAINT  CK_Reserva_Modalidad
		CHECK  ( Modalidad IN ('EN_LOCAL' , 'DOMICILIO') ) ,
	CONSTRAINT  CK_Reserva_Domicilio
		CHECK  ( ( Modalidad =    'DOMICILIO' AND DireccionId IS NOT NULL ) OR ( Modalidad =    'EN_LOCAL' AND DireccionId IS NULL ) ) ,
	CONSTRAINT  CK_Reserva_Precio
		CHECK  ( PrecioAcordado >    0 ) 
)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT PK_Reserva PRIMARY KEY  CLUSTERED (ReservaId ASC)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT UQ_Reserva_Turno UNIQUE (TurnoId  ASC)
GO

CREATE INDEX IX_Reserva_Cliente ON dbo.Reserva
( 
	ClienteId             ASC,
	FechaReservaUtc       DESC
)
GO

CREATE TABLE dbo.Sede
( 
	SedeId               int IDENTITY ( 1,1 ) ,
	NegocioId            int  NOT NULL ,
	DireccionId          int  NOT NULL ,
	Nombre               nvarchar(80)  NOT NULL ,
	Telefono             varchar(16)  NULL ,
	EsPrincipal          bit  NOT NULL 
	CONSTRAINT DF_Sede_EsPrincipal
		 DEFAULT  0,
	OfreceDelivery       bit  NOT NULL 
	CONSTRAINT DF_Sede_OfreceDelivery
		 DEFAULT  0,
	Activa               bit  NOT NULL 
	CONSTRAINT DF_Sede_Activa
		 DEFAULT  1,
	CONSTRAINT  CK_Sede_Telefono
		CHECK  ( Telefono NOT LIKE '%[^0-9+]%'    AND  LEN( Telefono ) >=    6 ) ,
	CONSTRAINT  CK_Sede_PrincipalActiva
		CHECK  ( EsPrincipal =    0 OR Activa =    1 ) 
)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT PK_Sede PRIMARY KEY  NONCLUSTERED (SedeId ASC)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT UQ_Sede_Direccion UNIQUE (DireccionId  ASC)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT UQ_Sede_Negocio_Nombre UNIQUE (NegocioId  ASC,Nombre  ASC)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT UX_Sede_Principal UNIQUE (NegocioId  ASC)
GO

CREATE TABLE dbo.Servicio
( 
	ServicioId           int IDENTITY ( 1,1 ) ,
	NegocioId            int  NOT NULL ,
	CategoriaId          int  NOT NULL ,
	Nombre               nvarchar(120)  NOT NULL ,
	Descripcion          nvarchar(500)  NULL ,
	DuracionMinutos      smallint  NOT NULL ,
	Precio               decimal(10,2)  NOT NULL ,
	AdmiteDomicilio      bit  NOT NULL 
	CONSTRAINT DF_Servicio_AdmiteDomicilio
		 DEFAULT  0,
	Activo               bit  NOT NULL 
	CONSTRAINT DF_Servicio_Activo
		 DEFAULT  1,
	CONSTRAINT  CK_Servicio_Duracion
		CHECK  ( DuracionMinutos BETWEEN 1 AND 720 ) ,
	CONSTRAINT  CK_Servicio_Precio
		CHECK  ( Precio >    0 ) 
)
GO

ALTER TABLE dbo.Servicio
	ADD CONSTRAINT PK_Servicio PRIMARY KEY  NONCLUSTERED (ServicioId ASC)
GO

ALTER TABLE dbo.Servicio
	ADD CONSTRAINT UQ_Servicio_Negocio_Nombre UNIQUE (NegocioId  ASC,Nombre  ASC)
GO

CREATE INDEX IX_Servicio_Categoria ON dbo.Servicio
( 
	CategoriaId           ASC
)
INCLUDE( Activo,Precio,NegocioId )
GO

CREATE TABLE dbo.Turno
( 
	TurnoId              int IDENTITY ( 1,1 ) ,
	HorarioId            int  NOT NULL ,
	FechaHoraInicioUtc   DATETIME2  NOT NULL ,
	FechaHoraFinUtc      DATETIME2  NOT NULL ,
	MotivoBloqueo        nvarchar(200)  NULL ,
	CONSTRAINT  CK_Turno_Rango
		CHECK  ( FechaHoraFinUtc >    FechaHoraInicioUtc ) 
)
GO

ALTER TABLE dbo.Turno
	ADD CONSTRAINT PK_Turno PRIMARY KEY  NONCLUSTERED (TurnoId ASC)
GO

CREATE INDEX IX_Turno_Horario ON dbo.Turno
( 
	HorarioId             ASC,
	FechaHoraInicioUtc    ASC
)
INCLUDE( MotivoBloqueo,FechaHoraFinUtc )
GO

CREATE TABLE dbo.Valoracion
( 
	ReservaId            int  NOT NULL ,
	Calificacion         tinyint  NOT NULL ,
	Comentario           nvarchar(500)  NULL ,
	FechaValoracionUtc   DATETIME2  NOT NULL 
	CONSTRAINT DF_Valoracion_Fecha
		 DEFAULT  SYSUTCDATETIME(),
	CONSTRAINT  CK_Valoracion_Calificacion
		CHECK  ( Calificacion BETWEEN 1 AND 5 ) 
)
GO

ALTER TABLE dbo.Valoracion
	ADD CONSTRAINT PK_Valoracion PRIMARY KEY  NONCLUSTERED (ReservaId ASC)
GO

ALTER TABLE dbo.Administrador
	ADD CONSTRAINT FK_Administrador_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.Cliente
	ADD CONSTRAINT FK_Cliente_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.Cliente
	ADD CONSTRAINT FK_Cliente_Direccion FOREIGN KEY (DireccionPredeterminadaId) REFERENCES dbo.Direccion(DireccionId)
GO

ALTER TABLE dbo.ComprobanteTributario
	ADD CONSTRAINT FK_ComprobanteTributario_Pago FOREIGN KEY (PagoId) REFERENCES dbo.Pago(PagoId)
GO

ALTER TABLE dbo.Direccion
	ADD CONSTRAINT FK_Direccion_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.Direccion
	ADD CONSTRAINT FK_Direccion_Distrito FOREIGN KEY (DistritoId) REFERENCES dbo.Distrito(DistritoId)
GO

ALTER TABLE dbo.Distrito
	ADD CONSTRAINT FK_Distrito_Provincia FOREIGN KEY (ProvinciaId) REFERENCES dbo.Provincia(ProvinciaId)
GO

ALTER TABLE dbo.HistorialEstadoReserva
	ADD CONSTRAINT FK_HistorialEstadoReserva_Reserva FOREIGN KEY (ReservaId) REFERENCES dbo.Reserva(ReservaId)
GO

ALTER TABLE dbo.HistorialEstadoReserva
	ADD CONSTRAINT FK_HistorialEstadoReserva_Estado FOREIGN KEY (Estado) REFERENCES dbo.EstadoReserva(Codigo)
GO

ALTER TABLE dbo.HistorialEstadoReserva
	ADD CONSTRAINT FK_HistorialEstadoReserva_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.Horario
	ADD CONSTRAINT FK_Horario_Profesional FOREIGN KEY (ProfesionalId) REFERENCES dbo.Profesional(ProfesionalId)
GO

ALTER TABLE dbo.Horario
	ADD CONSTRAINT FK_Horario_Sede FOREIGN KEY (SedeId) REFERENCES dbo.Sede(SedeId)
GO

ALTER TABLE dbo.Negocio
	ADD CONSTRAINT FK_Negocio_Prestador FOREIGN KEY (PrestadorId) REFERENCES dbo.Prestador(CuentaId)
GO

ALTER TABLE dbo.Pago
	ADD CONSTRAINT FK_Pago_Reserva FOREIGN KEY (ReservaId) REFERENCES dbo.Reserva(ReservaId)
GO

ALTER TABLE dbo.Prestador
	ADD CONSTRAINT FK_Prestador_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.Producto
	ADD CONSTRAINT FK_Producto_Negocio FOREIGN KEY (NegocioId) REFERENCES dbo.Negocio(NegocioId)
GO

ALTER TABLE dbo.Producto
	ADD CONSTRAINT FK_Producto_Categoria FOREIGN KEY (CategoriaId) REFERENCES dbo.Categoria(CategoriaId)
GO

ALTER TABLE dbo.Profesional
	ADD CONSTRAINT FK_Profesional_Negocio FOREIGN KEY (NegocioId) REFERENCES dbo.Negocio(NegocioId)
GO

ALTER TABLE dbo.Profesional
	ADD CONSTRAINT FK_Profesional_Cuenta FOREIGN KEY (CuentaId) REFERENCES dbo.Cuenta(CuentaId)
GO

ALTER TABLE dbo.ProfesionalServicio
	ADD CONSTRAINT FK_ProfesionalServicio_Profesional FOREIGN KEY (ProfesionalId) REFERENCES dbo.Profesional(ProfesionalId)
GO

ALTER TABLE dbo.ProfesionalServicio
	ADD CONSTRAINT FK_ProfesionalServicio_Servicio FOREIGN KEY (ServicioId) REFERENCES dbo.Servicio(ServicioId)
GO

ALTER TABLE dbo.Provincia
	ADD CONSTRAINT FK_Provincia_Departamento FOREIGN KEY (DepartamentoId) REFERENCES dbo.Departamento(DepartamentoId)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT FK_Reserva_Turno FOREIGN KEY (TurnoId) REFERENCES dbo.Turno(TurnoId)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT FK_Reserva_Cliente FOREIGN KEY (ClienteId) REFERENCES dbo.Cliente(CuentaId)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT FK_Reserva_Servicio FOREIGN KEY (ServicioId) REFERENCES dbo.Servicio(ServicioId)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT FK_Reserva_Direccion FOREIGN KEY (DireccionId) REFERENCES dbo.Direccion(DireccionId)
GO

ALTER TABLE dbo.Reserva
	ADD CONSTRAINT FK_Reserva_Estado FOREIGN KEY (Estado) REFERENCES dbo.EstadoReserva(Codigo)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT FK_Sede_Negocio FOREIGN KEY (NegocioId) REFERENCES dbo.Negocio(NegocioId)
GO

ALTER TABLE dbo.Sede
	ADD CONSTRAINT FK_Sede_Direccion FOREIGN KEY (DireccionId) REFERENCES dbo.Direccion(DireccionId)
GO

ALTER TABLE dbo.Servicio
	ADD CONSTRAINT FK_Servicio_Negocio FOREIGN KEY (NegocioId) REFERENCES dbo.Negocio(NegocioId)
GO

ALTER TABLE dbo.Servicio
	ADD CONSTRAINT FK_Servicio_Categoria FOREIGN KEY (CategoriaId) REFERENCES dbo.Categoria(CategoriaId)
GO

ALTER TABLE dbo.Turno
	ADD CONSTRAINT FK_Turno_Horario FOREIGN KEY (HorarioId) REFERENCES dbo.Horario(HorarioId)
GO

ALTER TABLE dbo.Valoracion
	ADD CONSTRAINT FK_Valoracion_Reserva FOREIGN KEY (ReservaId) REFERENCES dbo.Reserva(ReservaId)
GO


COMMIT TRANSACTION;
GO
