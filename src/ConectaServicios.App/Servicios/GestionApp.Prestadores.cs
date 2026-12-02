using System.Net;

namespace ConectaServicios.Cliente;

internal sealed partial class GestionApp
{
    private static string ReviewDate(DateTimeOffset date) => date.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    private async Task<CardData> SellerApplicationCard(AccountProfile profile, CancellationToken ct)
    {
        var application = await api.SellerApplicationAsync(ct);
        var submitted = application is null ? "" : $"Enviada el {ReviewDate(application.FechaSolicitudUtc)}.";
        var reviewed = application?.FechaRevisionUtc is { } date ? $"Revisada el {ReviewDate(date)}." : "";
        return (profile.EsPrestador, application?.EstadoSolicitud) switch
        {
            (true, _) => Link("Mi perfil de prestador", $"Perfil aprobado. {reviewed}".TrimEnd(), () => SellerForm(edit: true)),
            (false, null) => Link("Solicitar perfil de vendedor", "Completa tus datos como independiente o empresa.", () => SellerForm(edit: false)),
            (false, "PENDIENTE") => new("Solicitud en revisión", submitted),
            (false, "RECHAZADO") => new("Solicitud rechazada", $"{reviewed}\nMotivo: {application!.MotivoRevision}".TrimStart()),
            _ => new("Perfil de vendedor", "Actualiza la pantalla para consultar el estado vigente.")
        };
    }

    private async Task SellerForm(bool edit)
    {
        var account = await api.AccountAsync(default);
        if (!edit && (!account.EsCliente || account.EsPrestador || await api.SellerApplicationAsync() is not null))
        {
            await Refresh();
            return;
        }

        var profile = edit ? await api.ReadAsync("api/cuenta/prestador") : null;
        var fields = new List<FormField>
        {
            Select("tipoPrestador", "Tipo de prestador", Codes("INDEPENDIENTE", "EMPRESA"), profile, false),
            Select("tipoDocumento", "Tipo de documento", Codes("DNI", "CE", "PASAPORTE"), profile, false, false),
            Text("numeroDocumento", "Número de documento", profile, false), Text("ruc", "RUC", profile, false),
            Text("razonSocial", "Razón social", profile, false)
        };
        if (edit)
        {
            await Form("Perfil de vendedor", fields.ToArray(), async body => { await api.SaveAsync("api/cuenta/prestador", body); });
            return;
        }

        fields.Add(Toggle("aceptaCondicionesVendedor", "Acepto las condiciones de vendedor: publicar datos verídicos y atender los compromisos de mi negocio."));
        fields.Add(Toggle("aceptaPublicacion", "Acepto ser responsable de los precios, descripciones, imágenes y disponibilidad que publique."));
        fields.Add(Toggle("aceptaPedidos", "Acepto gestionar pedidos, reservas, entregas y cancelaciones según el estado registrado en la app."));
        await Form("Solicitar perfil de vendedor", fields.ToArray(), async body =>
        {
            try { await api.SubmitSellerApplicationAsync(body); }
            catch (ApiError ex) when (ex.Status == HttpStatusCode.Conflict)
            {
                if (await api.SellerApplicationAsync() is null) throw;
                await navigation.NavigationStack.Last().DisplayAlertAsync("Solicitud registrada",
                    "Tu cuenta ya tiene una solicitud. Consulta el estado en Mi cuenta y gestión.", "Aceptar");
            }
        }, "Un administrador revisará tus datos. Mientras tanto, puedes seguir usando tu cuenta como cliente.", "Enviar solicitud");
    }

    private Task SellerReviewQueue(int page = 1) => Push(new CollectionPage("Solicitudes de prestador", async ct =>
    {
        var applications = Rows(await api.PendingSellerApplicationsAsync(page, ct));
        var cards = applications.Select(application =>
        {
            var profile = application["perfil"]!;
            var name = $"{S(application, "nombres")} {S(application, "apellidoPaterno")}";
            return Link(name, $"{S(application, "correo")} · {S(profile, "tipoPrestador")}", () =>
                SellerReviewDetails(Id(profile, "cuentaId"), name, S(application, "correo"),
                    S(profile, "tipoPrestador"), $"{S(profile, "tipoDocumento")} {S(profile, "numeroDocumento")}".Trim(),
                    S(profile, "ruc"), S(profile, "razonSocial")));
        }).ToList();
        if (applications.Length == 50 && page < 100000)
            cards.Add(Link("Página siguiente", $"Página {page + 1}", () => SellerReviewQueue(page + 1)));
        return cards.ToArray();
    }, $"Pendientes de revisión · Página {page}"));

    private Task SellerReviewDetails(int accountId, string name, string email, string type, string document, string ruc, string company)
    {
        var details = new List<string> { email, $"Tipo: {type}" };
        if (document.Length > 0) details.Add($"Documento: {document}");
        if (ruc.Length > 0) details.Add($"RUC: {ruc}");
        if (company.Length > 0) details.Add($"Razón social: {company}");
        return Push(new CollectionPage("Revisar solicitud", _ => Task.FromResult<CardData[]>(
        [new(name, string.Join('\n', details), "", "", new CardAction("Aprobar", async () =>
        {
            var page = navigation.NavigationStack.Last();
            if (!await page.DisplayAlertAsync("Aprobar solicitud", $"¿Habilitar el perfil de vendedor de {name}?", "Aprobar", "Volver")) return;
            await SaveSellerReview(accountId, null);
            await navigation.PopAsync();
        }), new CardAction("Rechazar", async () =>
        {
            var detailPage = navigation.NavigationStack.Last();
            await Form("Rechazar solicitud", [Text("motivo", "Motivo del rechazo")], async body =>
            {
                await SaveSellerReview(accountId, S(body, "motivo"));
                navigation.RemovePage(detailPage);
            }, "La persona solicitante verá el motivo. Escribe hasta 500 caracteres.", "Rechazar solicitud");
        }))])));
    }

    private async Task SaveSellerReview(int accountId, string? reason)
    {
        try { await api.ReviewSellerApplicationAsync(accountId, reason); }
        catch (ApiError ex) when (ex.Status == HttpStatusCode.Conflict)
        { await navigation.NavigationStack.Last().DisplayAlertAsync("Solicitud revisada", ex.Message, "Aceptar"); }
    }
}
