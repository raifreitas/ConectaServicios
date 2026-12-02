using System.ComponentModel;

namespace ConectaServicios.Cliente;

internal sealed class ConfirmarPedidoViewModel(ApiClient api, ProductItem product, int initialQuantity = 1) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllProperties = new(string.Empty);
    private OrderRequest? submission;
    private int? destinationId;
    private bool homeDelivery;
    private bool completed;

    public event PropertyChangedEventHandler? PropertyChanged;
    public int Quantity { get; private set; } = Math.Clamp(initialQuantity, 1, Math.Max(1, product.MaximumOrderQuantity));
    public decimal EstimatedTotal => product.Precio * Quantity;
    public string EstimatedTotalText => Ui.Price(EstimatedTotal);
    public bool IsBusy { get; private set; }
    public bool CanDecrease => submission is null && !IsBusy && Quantity > 1;
    public bool CanIncrease => submission is null && !IsBusy && Quantity < product.MaximumOrderQuantity;
    public bool CanConfirm => !IsBusy && !completed && destinationId.HasValue && product.MaximumOrderQuantity > 0;
    public bool CanEditDelivery => submission is null && !IsBusy && !completed;
    public bool CanGoBack => !IsBusy && !completed;
    public string ConfirmText => submission is null || IsBusy ? "Confirmar pedido" : "Reintentar";
    public string? Status { get; private set; }
    public bool HasStatus => !string.IsNullOrEmpty(Status);
    public Color StatusColor { get; private set; } = Ui.Muted;

    internal void SetDestination(bool delivery, int? id)
    {
        if (!CanEditDelivery) return;
        homeDelivery = delivery;
        destinationId = id;
        Status = null;
        Refresh();
    }

    internal void Increase()
    {
        if (!CanIncrease) return;
        Quantity++;
        Refresh();
    }

    internal void Decrease()
    {
        if (!CanDecrease) return;
        Quantity--;
        Refresh();
    }

    internal async Task<OrderItem?> ConfirmAsync()
    {
        if (!CanConfirm) return null;

        // Tras una respuesta incierta, la clave y sus datos pertenecen al mismo intento.
        bool uncertain = submission is not null;
        var request = submission ??= new OrderRequest(product.NegocioId, Guid.NewGuid(),
            [new OrderLine(product.ProductoId, Quantity)], homeDelivery ? "DOMICILIO" : "RECOJO",
            homeDelivery ? destinationId : null, homeDelivery ? null : destinationId);
        IsBusy = true;
        Status = "Confirmando pedido…";
        StatusColor = Ui.Muted;
        Refresh();
        try
        {
            OrderItem order;
            try
            {
                order = await api.PlaceOrderAsync(request);
            }
            catch (Exception ex) when (CanRetry(ex))
            {
                uncertain = true;
                Status = "Recuperando el pedido con la misma clave…";
                Refresh();
                order = await api.PlaceOrderAsync(request);
            }

            completed = true;
            Status = "Pedido confirmado.";
            return order;
        }
        catch (Exception ex)
        {
            if (!uncertain && !CanRetry(ex)) submission = null;
            Status = submission is null
                ? ex.Message
                : "No se pudo confirmar el resultado. Reintenta el mismo pedido o consulta Mis pedidos antes de iniciar otro.";
            StatusColor = Ui.Error;
            return null;
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    private static bool CanRetry(Exception error) =>
        error is IOException || error is TimeoutException || error is InvalidDataException
        || error is ApiError apiError && (int)apiError.Status >= 500;

    private void Refresh() => PropertyChanged?.Invoke(this, AllProperties);
}
