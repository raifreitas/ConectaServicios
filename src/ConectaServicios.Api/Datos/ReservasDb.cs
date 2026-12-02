using Microsoft.EntityFrameworkCore;

namespace ConectaServicios.Api;

internal sealed class ReservasDb(DbContextOptions<ReservasDb> options) : DbContext(options)
{
    public DbSet<Cuenta> Cuentas => Set<Cuenta>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Prestador> Prestadores => Set<Prestador>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Departamento> Departamentos => Set<Departamento>();
    public DbSet<Provincia> Provincias => Set<Provincia>();
    public DbSet<Distrito> Distritos => Set<Distrito>();
    public DbSet<Direccion> Direcciones => Set<Direccion>();
    public DbSet<Administrador> Administradores => Set<Administrador>();
    public DbSet<Valoracion> Valoraciones => Set<Valoracion>();
    public DbSet<Negocio> Negocios => Set<Negocio>();
    public DbSet<Sede> Sedes => Set<Sede>();
    public DbSet<Profesional> Profesionales => Set<Profesional>();
    public DbSet<ProfesionalServicio> ProfesionalesServicios => Set<ProfesionalServicio>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<ArticuloCatalogo> ArticulosCatalogo => Set<ArticuloCatalogo>();
    public DbSet<Horario> Horarios => Set<Horario>();
    public DbSet<Turno> Turnos => Set<Turno>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<ReservaDomicilio> ReservasDomicilio => Set<ReservaDomicilio>();
    public DbSet<EstadoReserva> EstadosReserva => Set<EstadoReserva>();
    public DbSet<HistorialEstadoReserva> HistorialesEstadoReserva => Set<HistorialEstadoReserva>();
    public DbSet<ReservaProducto> ReservasProductos => Set<ReservaProducto>();
    public DbSet<DetalleReservaProducto> DetallesReservaProducto => Set<DetalleReservaProducto>();
    public DbSet<HistorialReservaProducto> HistorialesReservaProducto => Set<HistorialReservaProducto>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<EventoPago> EventosPago => Set<EventoPago>();
    public DbSet<Reembolso> Reembolsos => Set<Reembolso>();
    public DbSet<ComprobanteTributario> ComprobantesTributarios => Set<ComprobanteTributario>();

    public DbSet<EmpleadoNegocio> EmpleadosNegocio => Set<EmpleadoNegocio>();
    public DbSet<HistorialEmpleadoNegocio> HistorialesEmpleadoNegocio => Set<HistorialEmpleadoNegocio>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var empleado = model.Entity<EmpleadoNegocio>();
        empleado.ToTable("EmpleadoNegocio", "dbo");
        empleado.HasKey(x => new { x.NegocioId, x.CuentaId });
        empleado.Property(x => x.Rol).HasMaxLength(13).IsUnicode(false);
        empleado.Property(x => x.FechaAltaUtc).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        empleado.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);
        empleado.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);
        var acceso = model.Entity<HistorialEmpleadoNegocio>();
        acceso.ToTable("HistorialEmpleadoNegocio", "dbo");
        acceso.HasKey(x => x.HistorialId);
        acceso.Property(x => x.Rol).HasMaxLength(13).IsUnicode(false);
        acceso.Property(x => x.FechaCambioUtc).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        acceso.HasOne<EmpleadoNegocio>().WithMany().HasForeignKey(x => new { x.NegocioId, x.EmpleadoId }).OnDelete(DeleteBehavior.NoAction);
        acceso.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);

        var cuenta = model.Entity<Cuenta>();
        cuenta.ToTable("Cuenta", "dbo", table => table.UseSqlOutputClause(false));
        cuenta.HasKey(x => x.CuentaId);
        cuenta.Property(x => x.Correo).HasMaxLength(254);
        cuenta.Property(x => x.ContrasenaHash).IsUnicode(false).HasMaxLength(255);
        cuenta.Property(x => x.Nombres).HasMaxLength(100);
        cuenta.Property(x => x.ApellidoPaterno).HasMaxLength(60);
        cuenta.Property(x => x.ApellidoMaterno).HasMaxLength(60);
        cuenta.Property(x => x.Telefono).IsUnicode(false).HasMaxLength(16);
        cuenta.Property(x => x.FechaRegistroUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        cuenta.Property(x => x.Estado).IsUnicode(false).HasMaxLength(10);

        var cliente = model.Entity<Cliente>();
        cliente.ToTable("Cliente", "dbo", table => table.UseSqlOutputClause(false));
        cliente.HasKey(x => x.CuentaId);
        cliente.Property(x => x.CuentaId).ValueGeneratedNever();
        cliente.Property(x => x.FechaAltaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        cliente.HasOne(x => x.Cuenta).WithOne().HasForeignKey<Cliente>(x => x.CuentaId).IsRequired();

        var prestador = model.Entity<Prestador>();
        prestador.ToTable("Prestador", "dbo");
        prestador.HasKey(x => x.CuentaId);
        prestador.Property(x => x.CuentaId).ValueGeneratedNever();
        prestador.Property(x => x.TipoPrestador).IsRequired().IsUnicode(false).HasMaxLength(13);
        prestador.Property(x => x.TipoDocumento).IsUnicode(false).HasMaxLength(9);
        prestador.Property(x => x.NumeroDocumento).IsUnicode(false).HasMaxLength(12);
        prestador.Property(x => x.Ruc).HasColumnType("char(11)");
        prestador.Property(x => x.RazonSocial).HasMaxLength(150);
        prestador.Property(x => x.FechaAltaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        prestador.Property(x => x.EstadoSolicitud).IsUnicode(false).HasMaxLength(9).HasDefaultValue("PENDIENTE");
        prestador.Property(x => x.MotivoRevision).HasMaxLength(500);
        prestador.HasOne<Cuenta>().WithOne().HasForeignKey<Prestador>(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);
        prestador.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.AdministradorRevisionId).OnDelete(DeleteBehavior.NoAction);

        var categoria = model.Entity<Categoria>();
        categoria.ToTable("Categoria", "dbo");
        categoria.HasKey(x => x.CategoriaId);
        categoria.Property(x => x.CategoriaId).UseIdentityColumn();
        categoria.Property(x => x.Nombre).IsRequired().HasMaxLength(80);
        categoria.Property(x => x.Ambito).IsRequired().IsUnicode(false).HasMaxLength(8).HasDefaultValue("AMBOS");

        var departamento = model.Entity<Departamento>();
        departamento.ToTable("Departamento", "dbo");
        departamento.HasKey(x => x.DepartamentoId);
        departamento.Property(x => x.DepartamentoId).HasColumnType("char(2)");
        departamento.Property(x => x.Nombre).IsRequired().HasMaxLength(60);

        var provincia = model.Entity<Provincia>();
        provincia.ToTable("Provincia", "dbo");
        provincia.HasKey(x => x.ProvinciaId);
        provincia.Property(x => x.ProvinciaId).HasColumnType("char(4)");
        provincia.Property(x => x.DepartamentoId).HasColumnType("char(2)");
        provincia.Property(x => x.Nombre).IsRequired().HasMaxLength(60);
        provincia.HasOne<Departamento>().WithMany().HasForeignKey(x => x.DepartamentoId).OnDelete(DeleteBehavior.NoAction);

        var distrito = model.Entity<Distrito>();
        distrito.ToTable("Distrito", "dbo");
        distrito.HasKey(x => x.DistritoId);
        distrito.Property(x => x.DistritoId).HasColumnType("char(6)");
        distrito.Property(x => x.ProvinciaId).HasColumnType("char(4)");
        distrito.Property(x => x.Nombre).IsRequired().HasMaxLength(60);
        distrito.HasOne<Provincia>().WithMany().HasForeignKey(x => x.ProvinciaId).OnDelete(DeleteBehavior.NoAction);

        var direccion = model.Entity<Direccion>();
        direccion.ToTable("Direccion", "dbo", table => table.UseSqlOutputClause(false));
        direccion.HasKey(x => x.DireccionId);
        direccion.Property(x => x.DireccionId).UseIdentityColumn();
        direccion.Property(x => x.DistritoId).HasColumnType("char(6)");
        direccion.Property(x => x.Linea).IsRequired().HasMaxLength(200);
        direccion.Property(x => x.Referencia).HasMaxLength(200);
        direccion.Property(x => x.Latitud).HasPrecision(9, 6);
        direccion.Property(x => x.Longitud).HasPrecision(9, 6);
        direccion.Property(x => x.FechaRegistroUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        direccion.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);
        direccion.HasOne<Distrito>().WithMany().HasForeignKey(x => x.DistritoId).OnDelete(DeleteBehavior.NoAction);

        var administrador = model.Entity<Administrador>();
        administrador.ToTable("Administrador", "dbo");
        administrador.HasKey(x => x.CuentaId);
        administrador.Property(x => x.CuentaId).ValueGeneratedNever();
        administrador.Property(x => x.FechaAsignacionUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        administrador.HasOne<Cuenta>().WithOne().HasForeignKey<Administrador>(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);
        administrador.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.AsignadoPorCuentaId).OnDelete(DeleteBehavior.NoAction);

        var valoracion = model.Entity<Valoracion>();
        valoracion.ToTable("Valoracion", "dbo", table => table.UseSqlOutputClause(false));
        valoracion.HasKey(x => x.ReservaId);
        valoracion.Property(x => x.ReservaId).ValueGeneratedNever();
        valoracion.Property(x => x.Comentario).HasMaxLength(500);
        valoracion.Property(x => x.FechaValoracionUtc).HasDefaultValueSql("SYSUTCDATETIME()");

        var negocio = model.Entity<Negocio>();
        negocio.ToTable("Negocio", "dbo");
        negocio.HasKey(x => x.NegocioId);
        negocio.Property(x => x.NegocioId).UseIdentityColumn();
        negocio.Property(x => x.NombreComercial).IsRequired().HasMaxLength(120);
        negocio.Property(x => x.Descripcion).HasMaxLength(500);
        negocio.Property(x => x.FechaCreacionUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        negocio.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(10).HasDefaultValue("ACTIVO");
        negocio.HasOne<Prestador>().WithMany().HasForeignKey(x => x.PrestadorId).OnDelete(DeleteBehavior.NoAction);

        var sede = model.Entity<Sede>();
        sede.ToTable("Sede", "dbo");
        sede.HasKey(x => x.SedeId);
        sede.Property(x => x.SedeId).UseIdentityColumn();
        sede.Property(x => x.Nombre).IsRequired().HasMaxLength(80);
        sede.Property(x => x.Telefono).IsUnicode(false).HasMaxLength(16);
        sede.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);
        sede.HasOne<Direccion>().WithMany().HasForeignKey(x => x.DireccionId).OnDelete(DeleteBehavior.NoAction);

        var profesional = model.Entity<Profesional>();
        profesional.ToTable("Profesional", "dbo");
        profesional.HasKey(x => x.ProfesionalId);
        profesional.Property(x => x.ProfesionalId).UseIdentityColumn();
        profesional.Property(x => x.Nombres).HasMaxLength(100);
        profesional.Property(x => x.ApellidoPaterno).HasMaxLength(60);
        profesional.Property(x => x.ApellidoMaterno).HasMaxLength(60);
        profesional.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);
        profesional.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);

        var profesionalServicio = model.Entity<ProfesionalServicio>();
        profesionalServicio.ToTable("ProfesionalServicio", "dbo", table => table.UseSqlOutputClause(false));
        profesionalServicio.HasKey(x => new { x.ProfesionalId, x.ServicioId });
        profesionalServicio.HasOne<Profesional>().WithMany().HasForeignKey(x => x.ProfesionalId).OnDelete(DeleteBehavior.NoAction);
        profesionalServicio.HasOne<Servicio>().WithMany().HasForeignKey(x => x.ServicioId).OnDelete(DeleteBehavior.NoAction);

        var servicio = model.Entity<Servicio>();
        servicio.ToTable("Servicio", "dbo");
        servicio.HasKey(x => x.ServicioId);
        servicio.Property(x => x.ServicioId).UseIdentityColumn();
        servicio.Property(x => x.Nombre).IsRequired().HasMaxLength(120);
        servicio.Property(x => x.Descripcion).HasMaxLength(500);
        servicio.Property(x => x.Precio).HasPrecision(10, 2);
        servicio.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);
        servicio.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.NoAction);

        var producto = model.Entity<Producto>();
        producto.ToTable("Producto", "dbo");
        producto.HasKey(x => x.ProductoId);
        producto.Property(x => x.ProductoId).UseIdentityColumn();
        producto.Property(x => x.Nombre).IsRequired().HasMaxLength(120);
        producto.Property(x => x.Descripcion).HasMaxLength(500);
        producto.Property(x => x.Precio).HasPrecision(10, 2);
        producto.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);
        producto.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.NoAction);
        producto.HasOne<ArticuloCatalogo>().WithMany().HasForeignKey(x => x.ArticuloId).OnDelete(DeleteBehavior.NoAction);

        var articulo = model.Entity<ArticuloCatalogo>();
        articulo.ToTable("ArticuloCatalogo", "dbo");
        articulo.HasKey(x => x.ArticuloId);
        articulo.Property(x => x.Nombre).HasMaxLength(120);
        articulo.Property(x => x.Marca).HasMaxLength(80);
        articulo.Property(x => x.Presentacion).HasMaxLength(80);

        var horario = model.Entity<Horario>();
        horario.ToTable("Horario", "dbo", table => table.UseSqlOutputClause(false));
        horario.HasKey(x => x.HorarioId);
        horario.Property(x => x.HorarioId).UseIdentityColumn();
        horario.HasOne<Profesional>().WithMany().HasForeignKey(x => x.ProfesionalId).OnDelete(DeleteBehavior.NoAction);
        horario.HasOne<Sede>().WithMany().HasForeignKey(x => x.SedeId).OnDelete(DeleteBehavior.NoAction);

        var turno = model.Entity<Turno>();
        turno.ToTable("Turno", "dbo", table => table.UseSqlOutputClause(false));
        turno.HasKey(x => x.TurnoId);
        turno.Property(x => x.TurnoId).UseIdentityColumn();
        turno.Property(x => x.MotivoBloqueo).HasMaxLength(200);
        turno.HasOne<Horario>().WithMany().HasForeignKey(x => x.HorarioId).OnDelete(DeleteBehavior.NoAction);

        var estadoReserva = model.Entity<EstadoReserva>();
        estadoReserva.ToTable("EstadoReserva", "dbo");
        estadoReserva.HasKey(x => x.Codigo);
        estadoReserva.Property(x => x.Codigo).IsUnicode(false).HasMaxLength(12);
        estadoReserva.Property(x => x.Descripcion).IsRequired().HasMaxLength(100);

        var reserva = model.Entity<Reserva>();
        reserva.ToTable("Reserva", "dbo", table => table.UseSqlOutputClause(false));
        reserva.HasKey(x => x.ReservaId);
        reserva.Property(x => x.ReservaId).UseIdentityColumn();
        reserva.Property(x => x.PrecioAcordado).HasPrecision(10, 2);
        reserva.Property(x => x.FechaReservaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        reserva.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(12).HasDefaultValue("PENDIENTE");
        reserva.Property(x => x.Version).IsRowVersion();
        reserva.HasOne<Turno>().WithMany().HasForeignKey(x => x.TurnoId).OnDelete(DeleteBehavior.NoAction);
        reserva.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.NoAction);
        reserva.HasOne<Servicio>().WithMany().HasForeignKey(x => x.ServicioId).OnDelete(DeleteBehavior.NoAction);
        reserva.HasOne<EstadoReserva>().WithMany().HasForeignKey(x => x.Estado).OnDelete(DeleteBehavior.NoAction);

        var reservaDomicilio = model.Entity<ReservaDomicilio>();
        reservaDomicilio.ToTable("ReservaDomicilio", "dbo", table => table.UseSqlOutputClause(false));
        reservaDomicilio.HasKey(x => x.ReservaId);
        reservaDomicilio.Property(x => x.ReservaId).ValueGeneratedNever();
        reservaDomicilio.HasOne<Reserva>().WithOne().HasForeignKey<ReservaDomicilio>(x => x.ReservaId).OnDelete(DeleteBehavior.Cascade);
        reservaDomicilio.HasOne<Direccion>().WithMany().HasForeignKey(x => x.DireccionId).OnDelete(DeleteBehavior.NoAction);

        var historial = model.Entity<HistorialEstadoReserva>();
        historial.ToTable("HistorialEstadoReserva", "dbo");
        historial.HasKey(x => x.HistorialId);
        historial.Property(x => x.HistorialId).UseIdentityColumn();
        historial.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(12);
        historial.Property(x => x.FechaCambioUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        historial.Property(x => x.Motivo).HasMaxLength(200);
        historial.HasOne<Reserva>().WithMany().HasForeignKey(x => x.ReservaId).OnDelete(DeleteBehavior.NoAction);
        historial.HasOne<EstadoReserva>().WithMany().HasForeignKey(x => x.Estado).OnDelete(DeleteBehavior.NoAction);
        historial.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);

        var reservaProducto = model.Entity<ReservaProducto>();
        reservaProducto.ToTable("ReservaProducto", "dbo");
        reservaProducto.HasKey(x => x.ReservaProductoId);
        reservaProducto.HasAlternateKey(x => x.ClaveOperacion);
        reservaProducto.Property(x => x.ReservaProductoId).UseIdentityColumn();
        reservaProducto.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(12).HasDefaultValue("RESERVADA");
        reservaProducto.Property(x => x.FechaReservaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        reservaProducto.Property(x => x.Version).IsRowVersion();
        reservaProducto.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.NoAction);
        reservaProducto.HasOne<Negocio>().WithMany().HasForeignKey(x => x.NegocioId).OnDelete(DeleteBehavior.NoAction);

        var detalleReservaProducto = model.Entity<DetalleReservaProducto>();
        detalleReservaProducto.ToTable("DetalleReservaProducto", "dbo");
        detalleReservaProducto.HasKey(x => new { x.ReservaProductoId, x.ProductoId });
        detalleReservaProducto.Property(x => x.PrecioUnitario).HasPrecision(10, 2);
        detalleReservaProducto.HasOne<ReservaProducto>().WithMany().HasForeignKey(x => x.ReservaProductoId).OnDelete(DeleteBehavior.NoAction);
        detalleReservaProducto.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.NoAction);

        var historialReservaProducto = model.Entity<HistorialReservaProducto>();
        historialReservaProducto.ToTable("HistorialReservaProducto", "dbo");
        historialReservaProducto.HasKey(x => x.HistorialId);
        historialReservaProducto.Property(x => x.HistorialId).UseIdentityColumn();
        historialReservaProducto.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(12);
        historialReservaProducto.Property(x => x.Motivo).HasMaxLength(200);
        historialReservaProducto.Property(x => x.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        historialReservaProducto.HasOne<ReservaProducto>().WithMany().HasForeignKey(x => x.ReservaProductoId).OnDelete(DeleteBehavior.NoAction);
        historialReservaProducto.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);

        var pago = model.Entity<Pago>();
        pago.ToTable("Pago", "dbo", table => table.UseSqlOutputClause(false));
        pago.HasKey(x => x.PagoId).HasName("PK_Pago").IsClustered(false);
        pago.Property(x => x.PagoId).UseIdentityColumn();
        pago.Property(x => x.Monto).HasPrecision(10, 2);
        pago.Property(x => x.MetodoPago).IsRequired().IsUnicode(false).HasMaxLength(13);
        pago.Property(x => x.ReferenciaPasarela).IsUnicode(false).HasMaxLength(100);
        pago.Property(x => x.FechaPagoUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        pago.Property(x => x.Estado).IsRequired().IsUnicode(false).HasMaxLength(11).HasDefaultValue("PENDIENTE");
        pago.Property(x => x.Simulado).HasDefaultValue(false);
        pago.HasOne<Reserva>().WithMany().HasForeignKey(x => x.ReservaId).OnDelete(DeleteBehavior.NoAction);
        pago.HasOne<ReservaProducto>().WithMany().HasForeignKey(x => x.ReservaProductoId).OnDelete(DeleteBehavior.NoAction);
        pago.HasIndex(x => x.ReservaId, "IX_Pago_Reserva");
        pago.HasIndex(x => x.ReservaId, "UX_Pago_ReservaAprobado").IsUnique().HasFilter("[Estado]='APROBADO' AND [ReservaId] IS NOT NULL");
        pago.HasIndex(x => x.ReservaProductoId, "UX_Pago_ProductoAprobado").IsUnique().HasFilter("[Estado]='APROBADO' AND [ReservaProductoId] IS NOT NULL");
        pago.HasIndex(x => x.ClaveOperacion, "UX_Pago_Clave").IsUnique().HasFilter("[ClaveOperacion] IS NOT NULL");

        var eventoPago = model.Entity<EventoPago>();
        eventoPago.ToTable("EventoPago", "dbo");
        eventoPago.HasKey(x => x.EventoId);
        eventoPago.Property(x => x.EventoId).ValueGeneratedNever();
        eventoPago.Property(x => x.Resultado).IsRequired().IsUnicode(false).HasMaxLength(11);
        eventoPago.Property(x => x.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        eventoPago.HasOne<Pago>().WithMany().HasForeignKey(x => x.PagoId).OnDelete(DeleteBehavior.NoAction);
        eventoPago.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);

        var reembolso = model.Entity<Reembolso>();
        reembolso.ToTable("Reembolso", "dbo");
        reembolso.HasKey(x => x.ReembolsoId);
        reembolso.Property(x => x.ReembolsoId).UseIdentityColumn();
        reembolso.HasAlternateKey(x => x.PagoId);
        reembolso.Property(x => x.Monto).HasPrecision(10, 2);
        reembolso.Property(x => x.Motivo).IsRequired().HasMaxLength(200);
        reembolso.Property(x => x.FechaUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        reembolso.HasOne<Pago>().WithOne().HasForeignKey<Reembolso>(x => x.PagoId).OnDelete(DeleteBehavior.NoAction);
        reembolso.HasOne<Cuenta>().WithMany().HasForeignKey(x => x.CuentaId).OnDelete(DeleteBehavior.NoAction);

        var comprobante = model.Entity<ComprobanteTributario>();
        comprobante.ToTable("ComprobanteTributario", "dbo", table => table.UseSqlOutputClause(false));
        comprobante.HasKey(x => x.ComprobanteId).HasName("PK_ComprobanteTributario").IsClustered(false);
        comprobante.Property(x => x.ComprobanteId).UseIdentityColumn();
        comprobante.HasAlternateKey(x => x.PagoId).HasName("UQ_ComprobanteTributario_Pago");
        comprobante.HasAlternateKey(x => new { x.EmisorRuc, x.Serie, x.Correlativo }).HasName("UQ_ComprobanteTributario_Numero");
        comprobante.Property(x => x.TipoComprobante).IsRequired().IsUnicode(false).HasMaxLength(7)
            .HasComputedColumnSql("CONVERT(varchar(7), CASE LEFT(Serie,1) WHEN 'B' THEN 'BOLETA' WHEN 'F' THEN 'FACTURA' END)", stored: false);
        comprobante.Property(x => x.Serie).IsRequired().HasColumnType("char(4)");
        comprobante.Property(x => x.EmisorRuc).IsRequired().HasColumnType("char(11)");
        comprobante.Property(x => x.EmisorRazonSocial).IsRequired().HasMaxLength(150);
        comprobante.Property(x => x.ReceptorTipoDocumento).IsRequired().IsUnicode(false).HasMaxLength(9);
        comprobante.Property(x => x.ReceptorNumeroDocumento).IsRequired().IsUnicode(false).HasMaxLength(12);
        comprobante.Property(x => x.ReceptorNombre).IsRequired().HasMaxLength(150);
        comprobante.Property(x => x.FechaEmisionUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        comprobante.Property(x => x.Simulado).HasDefaultValue(false);
        comprobante.HasOne<Pago>().WithOne().HasForeignKey<ComprobanteTributario>(x => x.PagoId).OnDelete(DeleteBehavior.NoAction);
    }
}
