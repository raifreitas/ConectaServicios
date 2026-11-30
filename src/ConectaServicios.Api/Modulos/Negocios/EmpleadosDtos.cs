namespace ConectaServicios.Api;
internal record AltaEmpleado(string Correo, string Rol);
internal record CambioEmpleado(string Rol, bool Activo);
internal record EmpleadoItem(int CuentaId, string Nombres, string ApellidoPaterno, string Correo, string Rol, bool Activo);
internal record NegocioColaborador(int NegocioId, string NombreComercial, string Rol, bool GestionaAgenda, bool GestionaReservas, bool GestionaPedidos);
