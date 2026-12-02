using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

// Coordinates application flows. Views and reusable form controls are declared in XAML.
internal sealed partial class GestionApp(ApiClient api, INavigation navigation)
{
    private static string S(JsonNode? node, string key) => node?[key]?.ToString() ?? "";
    private static int Id(JsonNode node, string key) => node[key]!.GetValue<int>();
    private static bool Yes(JsonNode node, string key) => node[key]?.GetValue<bool>() == true;
    private static JsonNode[] Rows(JsonNode? node) => node is JsonArray a ? a.OfType<JsonNode>().ToArray() : [];
    private Task Push(Page page) => navigation.PushAsync(page);
    private Task Refresh() => navigation.NavigationStack.LastOrDefault() is CollectionPage page ? page.ReloadAsync() : Task.CompletedTask;
    private static FormField Text(string key, string label, JsonNode? data = null, bool required = true, string kind = "text", string hint = "") =>
        new(key, label, kind, required, hint, data?[key]);
    private static FormField Toggle(string key, string label, JsonNode? data = null, bool initial = false) =>
        new(key, label, "bool", initial: data?[key] ?? JsonValue.Create(initial));
    private static FormField Select(string key, string label, Choice[] choices, JsonNode? data = null, bool numeric = true, bool required = true) =>
        new(key, label, "choice", required, initial: data?[key], options: choices) { NumericChoice = numeric };
    private static Choice[] Codes(params string[] codes) => codes.Select(c => new Choice(c, c.Replace('_', ' '))).ToArray();
    private static Choice[] Options(JsonNode? data, string key, string label = "nombre") => Rows(data).Select(n => new Choice(S(n, key), S(n, label))).ToArray();
    private Task Form(string title, FormField[] fields, Func<JsonObject, Task> save, string description = "") =>
        Push(new FormPage(new FormViewModel(title, description, fields, save)));
    private Task List(string title, string path, Func<JsonNode, CardData> render, string notice = "", params CardAction[] actions) =>
        Push(new CollectionPage(title, async ct => Rows(await api.ReadAsync(path, ct)).Select(render).ToArray(), notice, actions));
    private Task Menu(string title, params (string Label, string Detail, Func<Task> Open)[] entries) =>
        Push(new CollectionPage(title, _ => Task.FromResult(entries.Select(e => new CardData(e.Label, e.Detail, "", "", new CardAction("Abrir", e.Open))).ToArray())));
    private async Task Delete(string path, string label)
    {
        var page = navigation.NavigationStack.Last();
        if (!await page.DisplayAlertAsync("Confirmar", label, "Confirmar", "Volver")) return;
        await api.DeleteAsync(path); await Refresh();
    }

    internal Task OpenAsync() => Push(new CollectionPage("Mi cuenta y gestión", async ct =>
    {
        var profile = await api.AccountAsync(ct);
        var cards = new List<CardData> { Link("Mi perfil", "Consulta y actualiza tus datos", Profile) };
        if (profile.EsCliente) cards.Add(Link("Mis direcciones", "Direcciones de atención a domicilio", Addresses));
        else cards.Add(Link("Activar perfil de cliente", "Reservar servicios y pedir productos", async () =>
        {
            await api.SaveAsync("api/cuenta/cliente", new(), true); await Refresh();
        }));
        cards.Add(Link(profile.EsPrestador ? "Mi perfil de prestador" : "Ofrecer servicios o productos", "Independiente o empresa", () => Provider(profile.EsPrestador)));
        if (profile.EsPrestador) cards.Add(Link("Mis negocios", "Sedes, catálogo, profesionales y equipo", Businesses));
        var collaborations = Rows(await api.ReadAsync("api/cuenta/negocios-colaborador", ct));
        cards.AddRange(collaborations.Select(b => Link(S(b, "nombreComercial"), $"Colaborador · {S(b, "rol")}", () => BusinessMenu(Id(b,"negocioId"), false, b))));
        if (profile.EsAdministrador) cards.Add(Link("Administración", "Categorías y administradores", Administration));
        return cards.ToArray();
    }));
    internal async Task OpenSellerAsync()
    {
        var profile = await api.AccountAsync(default);
        var owned = profile.EsPrestador ? Rows(await api.ReadAsync("api/negocios")) : [];
        var collaborations = Rows(await api.ReadAsync("api/cuenta/negocios-colaborador"));
        if (owned.Length == 1 && collaborations.Length == 0)
        {
            await BusinessMenu(Id(owned[0], "negocioId"), true);
            return;
        }
        if (owned.Length == 0 && collaborations.Length == 1)
        {
            await BusinessMenu(Id(collaborations[0], "negocioId"), false, collaborations[0]);
            return;
        }
        var rows = owned.Select(b => Link(S(b,"nombreComercial"), "Titular · " + S(b,"estado"),
            () => BusinessMenu(Id(b,"negocioId"),true)))
            .Concat(collaborations.Select(b => Link(S(b,"nombreComercial"), "Equipo · " + S(b,"rol"),
                () => BusinessMenu(Id(b,"negocioId"),false,b)))).ToArray();
        await Push(new CollectionPage("Panel del vendedor", _ => Task.FromResult(rows),
            "Elige el negocio que vas a gestionar.", profile.EsPrestador ? [new CardAction("Crear negocio", NewBusiness)] : []));
    }
    private static CardData Link(string title, string detail, Func<Task> open) => new(title, detail, "", "", new CardAction("Abrir", open));

    private async Task Profile()
    {
        var p = await api.ReadAsync("api/cuenta");
        await Form("Mi perfil", [Text("correo","Correo electrónico",p), Text("nombres","Nombres",p), Text("apellidoPaterno","Apellido paterno",p),
            Text("apellidoMaterno","Apellido materno",p,false), Text("telefono","Teléfono",p,false)],
            async body => { await api.SaveAsync("api/cuenta", body); }, $"Cuenta #{S(p,"cuentaId")} · {S(p,"estado")}");
    }
    internal Task OpenAddressesAsync() => Addresses();
    private async Task Provider(bool existing)
    {
        var p = existing ? await api.ReadAsync("api/cuenta/prestador") : null;
        var fields = new List<FormField> { Select("tipoPrestador","Tipo de prestador",Codes("INDEPENDIENTE","EMPRESA"),p,false),
            Select("tipoDocumento","Tipo de documento",Codes("DNI","CE","PASAPORTE"),p,false,false),
            Text("numeroDocumento","Número de documento",p,false), Text("ruc","RUC",p,false), Text("razonSocial","Razón social",p,false) };
        if (!existing)
        {
            fields.Add(Toggle("aceptaCondicionesVendedor","Acepto las condiciones de vendedor: publicar datos verídicos y atender los compromisos de mi negocio."));
            fields.Add(Toggle("aceptaPublicacion","Acepto ser responsable de los precios, descripciones, imágenes y disponibilidad que publique."));
            fields.Add(Toggle("aceptaPedidos","Acepto gestionar pedidos, reservas, entregas y cancelaciones según el estado registrado en la app."));
        }
        await Form(existing ? "Perfil de vendedor" : "Activar perfil de vendedor", fields.ToArray(),
            async body => { await api.SaveAsync("api/cuenta/prestador",body,!existing); },
            existing ? "Actualiza tus datos de vendedor." : "Completa tus datos y marca las tres aceptaciones para activar la gestión. Los pagos de la demo son simulados.");
    }
    internal Task StartSellerRegistrationAsync() => Provider(false);
    private Task Addresses() => List("Mis direcciones", "api/cuenta/direcciones", d => new(S(d,"linea"), $"{S(d,"distrito")} · {S(d,"referencia")}", Yes(d,"predeterminada") ? "Predeterminada" : "", "",
        new CardAction("Editar", () => AddressForm(d)),
        new CardAction("Usar como predeterminada", async () => { await api.SaveAsync($"api/cuenta/direcciones/{Id(d,"direccionId")}/predeterminada",null); await Refresh(); }),
        new CardAction("Eliminar", () => Delete($"api/cuenta/direcciones/{Id(d,"direccionId")}", "¿Eliminar esta dirección?"))),
        "Tus direcciones son privadas.", new CardAction("Añadir dirección", () => AddressForm(null)));
    private async Task<FormField[]> LocationFields(JsonNode? data)
    {
        // The geographical hierarchy prevents users having to know ubigeo codes.
        var departments = await api.ReadAsync("api/ubigeos/departamentos", authenticated:false);
        var provinces = string.IsNullOrEmpty(S(data,"departamentoId")) ? null : await api.ReadAsync($"api/ubigeos/departamentos/{S(data,"departamentoId")}/provincias",authenticated:false);
        var districts = string.IsNullOrEmpty(S(data,"provinciaId")) ? null : await api.ReadAsync($"api/ubigeos/provincias/{S(data,"provinciaId")}/distritos",authenticated:false);
        var department = Select("departamentoId","Departamento",Options(departments,"departamentoId"),data,false);
        var province = Select("provinciaId","Provincia",Options(provinces,"provinciaId"),data,false);
        var district = Select("distritoId","Distrito",Options(districts,"distritoId"),data,false);
        department.Changed = async field =>
        {
            var selection = field.Selected; province.Selected = null; district.Selected = null;
            province.Choices = []; district.Choices = [];
            if (selection is null) return;
            try { var result = await api.ReadAsync($"api/ubigeos/departamentos/{selection.Value}/provincias",authenticated:false); if (field.Selected == selection) province.Choices = Options(result,"provinciaId"); }
            catch (Exception ex) { await navigation.NavigationStack.Last().DisplayAlertAsync("Ubicación",ex.Message,"Aceptar"); }
        };
        province.Changed = async field =>
        {
            var selection = field.Selected; district.Selected = null; district.Choices = [];
            if (selection is null) return;
            try { var result = await api.ReadAsync($"api/ubigeos/provincias/{selection.Value}/distritos",authenticated:false); if (field.Selected == selection) district.Choices = Options(result,"distritoId"); }
            catch (Exception ex) { await navigation.NavigationStack.Last().DisplayAlertAsync("Ubicación",ex.Message,"Aceptar"); }
        };
        return [department,province,district,Text("linea","Dirección",data),Text("referencia","Referencia",data,false),
            Text("latitud","Latitud",data,false,"number","Opcional; hasta seis decimales. Completa también la longitud."),
            Text("longitud","Longitud",data,false,"number","Opcional; hasta seis decimales.")];
    }
    private async Task AddressForm(JsonNode? data)
    {
        var fields = await LocationFields(data);
        await Form(data is null ? "Añadir dirección" : "Editar dirección",fields,
            async body => { await api.SaveAsync(data is null ? "api/cuenta/direcciones" : $"api/cuenta/direcciones/{Id(data,"direccionId")}", body, data is null); });
    }
    private Task Businesses() => List("Mis negocios","api/negocios", b => Link(S(b,"nombreComercial"),S(b,"estado"), () => BusinessMenu(Id(b,"negocioId"),true)),
        "",new CardAction("Crear negocio",NewBusiness));
    private async Task NewBusiness()
    {
        var location = await LocationFields(null);
        await Form("Crear negocio y primera sede", [Text("nombreComercial","Nombre comercial"),Text("descripcion","Descripción",required:false),Text("nombre","Nombre de la primera sede"),Text("telefono","Teléfono",required:false), ..location, Toggle("ofreceDelivery","Ofrece delivery")],
            async body =>
            {
                var sede = (JsonObject)body.DeepClone(); sede.Remove("nombreComercial"); sede.Remove("descripcion");
                await api.SaveAsync("api/negocios",new JsonObject { ["nombreComercial"] = S(body,"nombreComercial"), ["descripcion"] = body["descripcion"]?.DeepClone(), ["primeraSede"] = sede },true);
            });
    }
    private async Task BusinessMenu(int businessId, bool owner, JsonNode? collaboration = null)
    {
        var name = owner ? S(await api.ReadAsync($"api/negocios/{businessId}"),"nombreComercial") : S(collaboration,"nombreComercial");
        var entries = new List<(string,string,Func<Task>)>();
        if (owner || collaboration is not null && Yes(collaboration,"gestionaPedidos")) entries.Add(("Pedidos","Consultar, entregar y cancelar",() => BusinessOrders(businessId)));
        if (owner)
        {
            entries.Add(("Productos","Publicar, editar y revisar existencias",() => Catalog(businessId,true)));
            entries.Add(("Notificaciones","Avisos de compras pagadas",() => Push(new NotificationsPage(api))));
            entries.Add(("Datos del negocio","Nombre, descripción y estado",() => EditBusiness(businessId)));
            entries.Add(("Sedes","Direcciones comerciales y ubicación",() => Sites(businessId)));
            entries.Add(("Servicios","Publicar, editar y desactivar",() => Catalog(businessId,false)));
            entries.Add(("Profesionales","Personas y servicios asignados",() => Professionals(businessId)));
            entries.Add(("Equipo","Acceso de empleados por rol",() => Employees(businessId)));
            entries.Add(("Pagos y reembolsos","Consulta y simulación local",() => Payments()));
        }
        if (owner || collaboration is not null && Yes(collaboration,"gestionaAgenda")) entries.Add(("Agenda","Horarios, turnos y bloqueos",() => Agenda(businessId)));
        if (owner || collaboration is not null && Yes(collaboration,"gestionaReservas")) entries.Add(("Reservas","Confirmar, rechazar, cancelar y registrar atención",() => BusinessBookings(businessId)));
        await Menu($"Panel del vendedor · {name}",entries.ToArray());
    }
    private async Task EditBusiness(int id)
    {
        var b = await api.ReadAsync($"api/negocios/{id}");
        await Form("Editar negocio",[Text("nombreComercial","Nombre comercial",b),Text("descripcion","Descripción",b,false),Select("estado","Estado",Codes("ACTIVO","SUSPENDIDO","CERRADO"),b,false)],
            async body => { await api.SaveAsync($"api/negocios/{id}",body); });
    }
    private Task Sites(int id) => List("Sedes",$"api/negocios/{id}/sedes",s => Link(S(s,"nombre"),$"{S(s,"linea")} · {(Yes(s,"activa") ? "Activa" : "Inactiva")}",() => SiteForm(id,s)),
        "Las coordenadas de las sedes activas pueden mostrarse en el mapa público.",new CardAction("Añadir sede",() => SiteForm(id,null)));
    private async Task SiteForm(int id, JsonNode? data)
    {
        var location = await LocationFields(data);
        await Form("Sede",[Text("nombre","Nombre",data),Text("telefono","Teléfono",data,false),..location,Toggle("ofreceDelivery","Ofrece delivery",data),Toggle("esPrincipal","Sede principal",data),Toggle("activa","Activa",data,true)],
            async body => { await api.SaveAsync(data is null ? $"api/negocios/{id}/sedes" : $"api/negocios/{id}/sedes/{Id(data,"sedeId")}",body,data is null); });
    }
    private Task Catalog(int id, bool products)
    {
        var noun = products ? "productos" : "servicios";
        return List(products ? "Productos del negocio" : "Servicios del negocio",$"api/negocios/{id}/{noun}",s => new CardData(S(s,"nombre"),$"S/ {S(s,"precio")} · {(Yes(s,"activo") ? "Activo" : "Inactivo")}","","",
            new CardAction("Editar",() => CatalogForm(id,products,s)),
            new CardAction("Poner imagen",() => PickImage(noun,Id(s,products ? "productoId" : "servicioId")))),
            "Desactiva un registro desde Editar para retirarlo del catálogo.",new CardAction(products ? "Añadir producto" : "Añadir servicio",() => CatalogForm(id,products,null)));
    }
    private async Task PickImage(string kind, int id)
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Elige una imagen JPEG, PNG o WebP", FileTypes = FilePickerFileType.Images });
        if (file is null) return;
        await api.UploadImageAsync(kind,id,file);
        await navigation.NavigationStack.Last().DisplayAlertAsync("Imagen", "Imagen guardada.", "Aceptar");
    }
    internal Task PickAvatarAsync(int accountId) => PickImage("cuentas", accountId);
    private async Task CatalogForm(int id, bool products, JsonNode? data)
    {
        var categories = Rows(await api.ReadAsync("api/categorias",authenticated:false)).Where(c => S(c,"ambito") == (products ? "PRODUCTO" : "SERVICIO") || S(c,"ambito") == "AMBOS").Select(c => new Choice(S(c,"categoriaId"),S(c,"nombre"))).ToArray();
        var fields = new List<FormField> { Select("categoriaId","Categoría",categories,data), Text("nombre","Nombre",data),Text("descripcion","Descripción",data,false),Text("precio","Precio (S/)",data,kind:"number"),Toggle("activo","Activo",data,true) };
        if (products) { fields.Add(Toggle("controlaStock","Controlar existencias",data)); fields.Add(Text("stockDisponible","Existencias disponibles",data,false,"integer")); }
        else { fields.Add(Text("duracionMinutos","Duración en minutos",data,kind:"integer")); fields.Add(Toggle("admiteDomicilio","Atiende a domicilio",data)); }
        string path = $"api/negocios/{id}/{(products ? "productos" : "servicios")}";
        if (data is not null) path += $"/{Id(data,products ? "productoId" : "servicioId")}";
        await Form(products ? "Producto" : "Servicio", fields.ToArray(),async body => { await api.SaveAsync(path,body,data is null); });
    }
    private Task Professionals(int id) => List("Profesionales",$"api/negocios/{id}/profesionales",p => new($"{S(p,"nombres")} {S(p,"apellidoPaterno")}",Yes(p,"activo") ? "Activo" : "Inactivo","","",
        new CardAction("Editar",() => ProfessionalForm(id,p)),new CardAction("Servicios asignados",() => Assignments(id,Id(p,"profesionalId")))),"",new CardAction("Añadir profesional",() => ProfessionalForm(id,null)));
    private Task ProfessionalForm(int id, JsonNode? p) => Form("Profesional",[Text("cuentaId","Número de cuenta vinculada",p,false,"integer","Opcional. Si tiene cuenta, sus nombres se obtienen del perfil."),Text("nombres","Nombres",p,false),Text("apellidoPaterno","Apellido paterno",p,false),Text("apellidoMaterno","Apellido materno",p,false),Toggle("activo","Activo",p,true)],
        async body => { await api.SaveAsync(p is null ? $"api/negocios/{id}/profesionales" : $"api/negocios/{id}/profesionales/{Id(p,"profesionalId")}",body,p is null); });
    private Task Assignments(int businessId, int professionalId) => Push(new CollectionPage("Servicios asignados",async ct =>
    {
        string path = $"api/negocios/{businessId}/profesionales/{professionalId}/servicios";
        var assigned = Rows(await api.ReadAsync(path,ct)).Select(n => n.GetValue<int>()).ToHashSet();
        var services = Rows(await api.ReadAsync($"api/negocios/{businessId}/servicios",ct));
        return services.Select(s => { int id = Id(s,"servicioId"); bool has = assigned.Contains(id);
            return new CardData(S(s,"nombre"),has ? "Asignado" : "Sin asignar","","",new CardAction(has ? "Quitar asignación" : "Asignar",async () =>
            { if (has) await Delete($"{path}/{id}","¿Quitar este servicio del profesional?"); else { await api.SaveAsync($"{path}/{id}",null); await Refresh(); } })); }).ToArray();
    }));
    private Task Employees(int id) => List("Equipo del negocio",$"api/negocios/{id}/empleados",e => new($"{S(e,"nombres")} {S(e,"apellidoPaterno")}",$"{S(e,"correo")} · {S(e,"rol")}",Yes(e,"activo") ? "Activo" : "Revocado","",
        new CardAction("Editar permisos",() => EmployeeForm(id,e)),new CardAction("Revocar acceso",() => Delete($"api/negocios/{id}/empleados/{Id(e,"cuentaId")}","¿Revocar el acceso de esta persona al negocio?"))),
        "Cada empleado utiliza su propia cuenta.",new CardAction("Añadir empleado",() => EmployeeForm(id,null)),new CardAction("Historial",() => History("Historial de permisos",$"api/negocios/{id}/empleados/historial")));
    private Task EmployeeForm(int id, JsonNode? e)
    {
        var fields = new List<FormField>();
        if (e is null) fields.Add(Text("correo","Correo de la cuenta existente"));
        fields.Add(Select("rol","Rol",Codes("RECEPCIONISTA","PEDIDOS","ENCARGADO"),e,false));
        if (e is not null) fields.Add(Toggle("activo","Acceso activo",e));
        return Form("Permisos del empleado",fields.ToArray(),async body => { await api.SaveAsync(e is null ? $"api/negocios/{id}/empleados" : $"api/negocios/{id}/empleados/{Id(e,"cuentaId")}",body,e is null); });
    }
    private Task Administration() => Menu("Administración",("Categorías","Servicios y productos",Categories),("Administradores","Acceso administrativo",Administrators));
    private Task Categories() => List("Categorías","api/administracion/categorias",c => new(S(c,"nombre"),S(c,"ambito"),"","",new CardAction("Editar",() => CategoryForm(c)),new CardAction("Eliminar",() => Delete($"api/administracion/categorias/{Id(c,"categoriaId")}","¿Eliminar esta categoría?"))),"",new CardAction("Añadir categoría",() => CategoryForm(null)));
    private Task CategoryForm(JsonNode? c) => Form("Categoría",[Text("nombre","Nombre",c),Select("ambito","Ámbito",Codes("SERVICIO","PRODUCTO","AMBOS"),c,false)],
        async body => { await api.SaveAsync(c is null ? "api/administracion/categorias" : $"api/administracion/categorias/{Id(c,"categoriaId")}",body,c is null); });
    private Task Administrators() => List("Administradores","api/administracion/administradores",a => new($"{S(a,"nombres")} {S(a,"apellidoPaterno")}",S(a,"correo"),$"Cuenta #{S(a,"cuentaId")}"),"",new CardAction("Asignar administrador",() => Form("Asignar administrador",[Text("cuentaId","Número de cuenta",kind:"integer")],async body =>
    {
        if (!await navigation.NavigationStack.Last().DisplayAlertAsync("Asignar administrador","Esta cuenta podrá administrar categorías y asignar administradores.","Asignar","Volver")) throw new InvalidOperationException("Asignación cancelada.");
        await api.SaveAsync("api/administracion/administradores",body,true);
    })));
}
