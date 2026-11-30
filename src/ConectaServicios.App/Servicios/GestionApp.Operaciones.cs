using System.Text.Json.Nodes;

namespace ConectaServicios.Cliente;

internal sealed partial class GestionApp
{
    private static readonly string[] Days = ["Lunes","Martes","Miércoles","Jueves","Viernes","Sábado","Domingo"];
    private static string DateLabel(string value) => DateTimeOffset.TryParse(value,out var date) ? $"{Ui.Day(date)} · {Ui.Hour(date)}" : value;
    private Task History(string title, string path) => List(title,path,h => new(
        S(h,"estado") is { Length: >0 } state ? state : S(h,"resultado") is { Length: >0 } result ? result : S(h,"rol"),
        S(h,"motivo"),DateLabel(S(h,"fechaCambioUtc") is { Length: >0 } changed ? changed : S(h,"fechaUtc")),
        h["empleadoId"] is not null ? $"Empleado #{S(h,"empleadoId")} · Actor #{S(h,"actorId")} · {(Yes(h,"activo") ? "Activo" : "Revocado")}" : $"Cuenta #{S(h,"cuentaId")}"));

    private Task Agenda(int id) => Push(new CollectionPage("Horarios de atención",async ct =>
    {
        var context = await api.ReadAsync($"api/negocios/{id}/agenda/contexto",ct);
        var schedules = Rows(await api.ReadAsync($"api/negocios/{id}/agenda/horarios",ct));
        return schedules.Select(h => {
            var professional = Rows(context["profesionales"]).FirstOrDefault(p => S(p,"profesionalId") == S(h,"profesionalId"));
            var site = Rows(context["sedes"]).FirstOrDefault(s => S(s,"sedeId") == S(h,"sedeId"));
            return new CardData($"{S(professional,"nombres")} {S(professional,"apellidoPaterno")}", $"{S(site,"nombre")} · {Days[Id(h,"diaSemana")-1]} · {S(h,"horaInicio")}–{S(h,"horaFin")}",
                $"Desde {S(h,"vigenciaDesde")}","",new CardAction("Editar horario",() => ScheduleForm(id,h)),new CardAction("Generar turnos",() => GenerateSlots(id,h)));
        }).ToArray();
    },"Hora de Perú. Los turnos respetan la duración de cada servicio.",new CardAction("Añadir horario",() => ScheduleForm(id,null)),new CardAction("Consultar turnos",() => BusinessSlots(id))));
    private async Task ScheduleForm(int id, JsonNode? h)
    {
        var context = await api.ReadAsync($"api/negocios/{id}/agenda/contexto");
        var people = Rows(context["profesionales"]).Select(p => new Choice(S(p,"profesionalId"),$"{S(p,"nombres")} {S(p,"apellidoPaterno")}")).ToArray();
        await Form("Horario de atención",[Select("profesionalId","Profesional",people,h),Select("sedeId","Sede",Options(context["sedes"],"sedeId"),h),
            Select("diaSemana","Día",Days.Select((day,index) => new Choice((index+1).ToString(),day)).ToArray(),h),
            Text("horaInicio","Hora de inicio",h,kind:"time"),Text("horaFin","Hora de fin",h,kind:"time"),
            Text("vigenciaDesde","Vigente desde",h,kind:"date"),Text("vigenciaHasta","Vigente hasta",h,false,"text","Opcional, formato AAAA-MM-DD; vacío significa sin fecha final.")],
            async body => { await api.SaveAsync(h is null ? $"api/negocios/{id}/agenda/horarios" : $"api/negocios/{id}/agenda/horarios/{Id(h,"horarioId")}",body,h is null); });
    }
    private async Task GenerateSlots(int id, JsonNode schedule)
    {
        var context = await api.ReadAsync($"api/negocios/{id}/agenda/contexto");
        var assigned = Rows(context["asignaciones"]).Where(a => S(a,"profesionalId") == S(schedule,"profesionalId")).Select(a => S(a,"servicioId")).ToHashSet();
        var services = Rows(context["servicios"]).Where(s => assigned.Contains(S(s,"servicioId"))).Select(s => new Choice(S(s,"servicioId"),$"{S(s,"nombre")} · {S(s,"duracionMinutos")} min")).ToArray();
        await Form("Generar turnos",[Select("servicioId","Servicio",services),Text("desde","Desde",kind:"date"),Text("hasta","Hasta",kind:"date")],async body =>
        {
            var result = await api.SaveAsync($"api/negocios/{id}/agenda/horarios/{Id(schedule,"horarioId")}/turnos",body,true);
            await navigation.NavigationStack.Last().DisplayAlertAsync("Turnos generados",$"Se crearon {S(result,"creados")} turnos.","Aceptar");
        });
    }
    private async Task BusinessSlots(int id)
    {
        var context = await api.ReadAsync($"api/negocios/{id}/agenda/contexto");
        await Menu("Agenda por servicio", Rows(context["servicios"]).Select(s =>
            (S(s,"nombre"), "Turnos y bloqueos", (Func<Task>)(() => SlotsForBusiness(id,Id(s,"servicioId"))))).ToArray());
    }
    private Task SlotsForBusiness(int businessId, int serviceId) => List("Turnos",$"api/servicios/{serviceId}/agenda", t =>
        new CardData(S(t,"profesional"),$"{S(t,"sede")} · {DateLabel(S(t,"inicioUtc"))}",S(t,"estado"),"",
            new CardAction("Bloqueo",() => Form("Bloqueo del turno",
                [Text("motivo","Motivo",required:false,hint:"Deja el motivo vacío para quitar el bloqueo.")],
                async body => { await api.SaveAsync($"api/negocios/{businessId}/agenda/turnos/{Id(t,"turnoId")}/bloqueo",body); }))));
    private Task BusinessBookings(int id) => List("Reservas del negocio",$"api/negocios/{id}/reservas",b => Link(S(b,"servicio"),$"{S(b,"estado")} · {DateLabel(S(b,"inicioUtc"))}",() => BookingDetails(Id(b,"reservaId"),b)));
    private Task BusinessOrders(int id) => List("Pedidos del negocio",$"api/negocios/{id}/reservas-productos",o => Link($"Pedido #{S(o,"reservaProductoId")}",$"{S(o,"estado")} · S/ {S(o,"total")}",() => OrderDetails(Id(o,"reservaProductoId"),true)));
    internal async Task BookingDetails(int id, JsonNode? managed = null)
    {
        var b = managed ?? await api.ReadAsync($"api/reservas/{id}");
        var actions = new List<CardAction> { new("Historial",() => History("Historial de reserva",$"api/reservas/{id}/historial")) };
        if (S(b,"estado") is "PENDIENTE" or "CONFIRMADA") actions.Add(new("Cambiar estado",() => BookingState(id,b,managed is not null)));
        if (managed is null && S(b,"estado") == "ATENDIDA") actions.Add(new("Valorar servicio",() => Form("Tu valoración",[Select("calificacion","Calificación",Enumerable.Range(1,5).Select(n => new Choice(n.ToString(),$"{n} de 5")).ToArray()),Text("comentario","Comentario",required:false)],async body => { await api.SaveAsync($"api/reservas/{id}/valoracion",body,true); })));
        await Push(new CollectionPage($"Reserva #{id}",_ => Task.FromResult(new[] { new CardData(S(b,"servicio"),$"{S(b,"profesional")} · {S(b,"sede")}\n{DateLabel(S(b,"inicioUtc"))}",S(b,"estado"),$"S/ {S(b,"precioAcordado")} · {S(b,"modalidad")}") }),"",actions.ToArray()));
    }
    private Task BookingState(int id, JsonNode b, bool manage)
    {
        var states = manage ? S(b,"estado") == "PENDIENTE" ? Codes("CONFIRMADA","RECHAZADA","CANCELADA") : Codes("ATENDIDA","CANCELADA") : Codes("CANCELADA");
        return Form("Estado de la reserva",[Select("estado","Nuevo estado",states,numeric:false),Text("motivo","Motivo",required:false,hint:"Obligatorio para cancelar o rechazar; máximo 200 caracteres.")],async body =>
        {
            body["version"] = b["version"]?.DeepClone(); await api.SaveAsync($"api/reservas/{id}/estado",body);
        },"Si otra persona cambió esta reserva, vuelve a consultar antes de repetir la operación.");
    }
    internal Task OrderDetails(int id, bool manage = false) => Push(new CollectionPage($"Pedido #{id}",async ct =>
    {
        var detail = await api.ReadAsync($"api/reservas-productos/{id}",ct); var order = detail["reserva"]!;
        var entrega=S(order,"modalidadEntrega") == "DOMICILIO" ? $"Entrega a domicilio: {S(order,"direccionEntrega")}" : S(order,"modalidadEntrega") == "RECOJO" ? $"Recojo en {S(order,"sedeRecojoDireccion")}" : "Modalidad no registrada";
        var rows = new List<CardData> { new($"Pedido #{id} · {S(order,"estado")}", $"Total S/ {S(order,"total")}",DateLabel(S(order,"fechaReservaUtc")),entrega,
            S(order,"estado") == "RESERVADA" ? [new CardAction("Cambiar estado",() => Form("Estado del pedido",[Select("estado","Nuevo estado",manage ? Codes("ENTREGADA","CANCELADA") : Codes("CANCELADA"),numeric:false),Text("motivo","Motivo",required:false,hint:"Obligatorio para cancelar.")],async body => { body["version"] = order["version"]?.DeepClone(); await api.SaveAsync($"api/reservas-productos/{id}/estado",body); }))] : []) };
        rows.AddRange(Rows(detail["productos"]).Select(p => new CardData(S(p,"nombre"),$"{S(p,"cantidad")} unidades · S/ {S(p,"precioUnitario")} por unidad")));
        return rows.ToArray();
    }));
    internal Task ServiceDetails(int id) => Push(new CollectionPage("Detalle del servicio",async ct =>
    {
        var s = await api.ReadAsync($"api/servicios/{id}",ct,false);
        return [new CardData(S(s,"nombre"),S(s,"descripcion"),S(s,"negocio"),$"S/ {S(s,"precio")} · {S(s,"duracionMinutos")} minutos",new CardAction("Valoraciones",() => Reviews(id)),new CardAction("Turnos disponibles",() => AvailableSlots(id)))];
    }));
    internal Task Reviews(int id, int page = 1) => Push(new CollectionPage("Valoraciones",async ct =>
    {
        var result = await api.ReadAsync($"api/valoraciones?servicioId={id}&pagina={page}",ct,false);
        var rows = new List<CardData> { new($"Promedio {S(result,"promedio")} de 5",$"{S(result,"total")} valoraciones · página {page}") };
        rows.AddRange(Rows(result["items"]).Select(v => new CardData($"{S(v,"calificacion")} de 5",S(v,"comentario"),DateLabel(S(v,"fechaValoracionUtc")))));
        if (Id(result,"total") > page * 20) rows.Add(Link("Más valoraciones","",() => Reviews(id,page+1)));
        return rows.ToArray();
    }));
    private Task AvailableSlots(int id) => List("Turnos disponibles",$"api/servicios/{id}/turnos",t => new(S(t,"profesional"),$"{S(t,"sede")} · {S(t,"direccion")}",DateLabel(S(t,"inicioUtc"))));
    internal Task Payments() => List("Mis pagos","api/pagos",p => Link($"Pago #{S(p,"pagoId")} · {S(p,"estado")}",$"S/ {S(p,"monto")} · {S(p,"metodoPago")}",() => PaymentDetails(Id(p,"pagoId"))),"SIMULACIÓN LOCAL · Sin dinero real");
    private async Task PaymentDetails(int id)
    {
        var p = await api.PaymentAsync(id);
        await Menu($"Pago #{id}",("Eventos","Resultados de la simulación",() => History("Eventos del pago",$"api/pagos/{id}/eventos")),
            ("Comprobante","Consultar documento simulado",() => Push(new ComprobantePage(api,p,$"Pago #{id}"))),
            ("Reembolso","Consultar o solicitar como titular del negocio",() => Refund(id)));
    }
    private async Task Refund(int id)
    {
        try
        {
            var r = await api.ReadAsync($"api/pagos/{id}/reembolso");
            await Push(new CollectionPage("Reembolso simulado",_ => Task.FromResult(new[] { new CardData($"S/ {S(r,"monto")}",S(r,"motivo"),DateLabel(S(r,"fechaUtc"))) })));
        }
        catch (ApiError ex) when (ex.Status == System.Net.HttpStatusCode.NotFound)
        {
            var profile = await api.AccountAsync(default);
            if (!profile.EsPrestador) { await navigation.NavigationStack.Last().DisplayAlertAsync("Reembolso","No hay un reembolso registrado.","Aceptar"); return; }
            await Form("Reembolso simulado",[Text("motivo","Motivo")],async body =>
            {
                if (!await navigation.NavigationStack.Last().DisplayAlertAsync("Confirmar reembolso","Se registrará un reembolso simulado completo. Solo el titular del negocio puede realizarlo.","Reembolsar","Volver")) throw new InvalidOperationException("Reembolso cancelado.");
                await api.SaveAsync($"api/pagos/{id}/reembolso",body,true);
            },"SIMULACIÓN LOCAL · Sin dinero real");
        }
    }
}
