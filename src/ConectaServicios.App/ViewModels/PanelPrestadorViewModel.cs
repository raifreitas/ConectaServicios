using System.ComponentModel;
using System.Net;

namespace ConectaServicios.Cliente;

internal enum PanelSection { Bookings, Orders, Receipts }

internal sealed record PanelBusiness(int Id, string Name, string Role, bool CanManageBookings, bool CanSeeOrders, bool IsOwner)
{
    public string Display => $"{Name} · {Role}";

    internal bool CanOpen(PanelSection section) => section switch
    {
        PanelSection.Bookings => CanManageBookings,
        PanelSection.Orders => CanSeeOrders,
        PanelSection.Receipts => IsOwner,
        _ => false
    };
}

internal sealed record PanelPayment(PaymentItem Payment, string Origin);

internal sealed class PanelPrestadorViewModel(ApiClient api) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllProperties = new(string.Empty);
    public event PropertyChangedEventHandler? PropertyChanged;
    internal PanelBusiness[] Businesses { get; private set; } = [];
    internal PanelBusiness? Selected { get; private set; }
    internal PanelSection Section { get; private set; } = PanelSection.Bookings;
    internal object[] Items { get; private set; } = [];
    internal bool IsBusy { get; private set; }
    internal string? Notice { get; private set; }

    internal Task RefreshAsync(CancellationToken ct) => ReadAsync(async () =>
    {
        await LoadAccessAsync(ct);
        await LoadItemsAsync(ct);
    }, ct);

    internal Task SelectAsync(PanelBusiness selected, CancellationToken ct) => ReadAsync(async () =>
    {
        Selected = selected;
        NormalizeSection();
        await LoadItemsAsync(ct);
    }, ct);

    internal Task SelectAsync(PanelSection section, CancellationToken ct) =>
        Selected?.CanOpen(section) == true ? ReadAsync(async () =>
        {
            Section = section;
            await LoadItemsAsync(ct);
        }, ct) : Task.CompletedTask;

    internal async Task ConfirmAsync(Booking booking, CancellationToken ct)
    {
        if (IsBusy || !api.SignedIn || Selected?.CanManageBookings != true || Section != PanelSection.Bookings
            || booking.Estado != "PENDIENTE" || booking.Version.Length != 8) return;

        IsBusy = true;
        Notice = "Confirmando reserva…";
        Notify();
        try
        {
            var confirmed = await api.ConfirmBookingAsync(booking);
            Items = Items.Select(item => item is Booking row && row.ReservaId == confirmed.ReservaId ? confirmed : item).ToArray();
            Notice = $"Reserva #{confirmed.ReservaId} confirmada.";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Notice = ex.Message;
            try
            {
                if (ex is ApiError { Status: HttpStatusCode.Forbidden or HttpStatusCode.NotFound })
                    await LoadAccessAsync(ct);
                await LoadItemsAsync(ct);
                if (ex is ApiError { Status: HttpStatusCode.Conflict })
                    Notice = "La reserva cambió. Se actualizó la lista con el estado registrado.";
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                Items = [];
                Notice = "No se pudo comprobar el estado actual. Pulsa Actualizar.";
            }
        }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    private async Task ReadAsync(Func<Task> load, CancellationToken ct)
    {
        if (IsBusy) return;
        IsBusy = true;
        Items = [];
        Notice = "Cargando…";
        Notify();
        try
        {
            await load();
            Notice = Selected is null
                ? "Esta cuenta no tiene negocios para gestionar."
                : Items.Length == 0 ? "Todavía no hay registros en esta sección." : null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            Notice = ex.Message;
            if (ex is ApiError { Status: HttpStatusCode.Forbidden or HttpStatusCode.NotFound } && api.SignedIn)
            {
                try { await LoadAccessAsync(ct); }
                catch (Exception) when (!ct.IsCancellationRequested) { }
            }
        }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    private async Task LoadAccessAsync(CancellationToken ct)
    {
        var access = await PanelAccess.ReadAsync(api, ct);
        var own = access.EsPrestador ? await api.OwnBusinessesAsync(ct) : [];
        ct.ThrowIfCancellationRequested();
        var ownedIds = own.Select(x => x.NegocioId).ToHashSet();
        var previous = Selected?.Id;
        Businesses = own.Select(x => new PanelBusiness(x.NegocioId, x.NombreComercial, "Titular", true, true, true))
            .Concat(access.Collaborations.Where(x => !ownedIds.Contains(x.NegocioId))
                .Select(x => new PanelBusiness(x.NegocioId, x.NombreComercial, x.Rol switch
                {
                    "RECEPCIONISTA" => "Recepcionista", "ENCARGADO" => "Encargado", "PEDIDOS" => "Pedidos", _ => x.Rol
                }, x.GestionaReservas, x.GestionaPedidos, false)))
            .ToArray();
        Selected = Businesses.FirstOrDefault(x => x.Id == previous) ?? Businesses.FirstOrDefault();
        NormalizeSection();
    }

    private void NormalizeSection()
    {
        if (Selected is { } business && !business.CanOpen(Section))
            Section = business.CanManageBookings ? PanelSection.Bookings : PanelSection.Orders;
    }

    private async Task LoadItemsAsync(CancellationToken ct)
    {
        if (Selected is not { } selected || !selected.CanOpen(Section)) { Items = []; return; }
        object[] rows;
        if (Section == PanelSection.Bookings)
        {
            var bookings = await api.BusinessBookingsAsync(selected.Id, ct);
            rows = bookings.OrderByDescending(x => x.Estado == "PENDIENTE").ThenBy(x => x.InicioUtc).ToArray();
        }
        else if (Section == PanelSection.Orders)
        {
            rows = await api.BusinessOrdersAsync(selected.Id, ct);
        }
        else
        {
            var orders = api.BusinessOrdersAsync(selected.Id, ct);
            var bookings = api.BusinessBookingsAsync(selected.Id, ct);
            var payments = api.PaymentsAsync(ct);
            await Task.WhenAll(orders, bookings, payments);
            var bookingIds = (await bookings).Select(x => x.ReservaId).ToHashSet();
            var orderIds = (await orders).Select(x => x.ReservaProductoId).ToHashSet();
            rows = (await payments)
                .Where(x => x is { Simulado: true, Estado: "APROBADO" }
                    && (x.ReservaId is int booking && bookingIds.Contains(booking)
                        || x.ReservaProductoId is int order && orderIds.Contains(order)))
                .Select(x => new PanelPayment(x, x.ReservaId is int booking ? $"Reserva #{booking}" : $"Pedido #{x.ReservaProductoId}"))
                .ToArray();
        }
        ct.ThrowIfCancellationRequested();
        Items = rows;
    }

    private void Notify() => PropertyChanged?.Invoke(this, AllProperties);
}
