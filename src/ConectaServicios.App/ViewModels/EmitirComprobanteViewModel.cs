using System.ComponentModel;
using System.Net;
using System.Text.RegularExpressions;

namespace ConectaServicios.Cliente;

internal sealed class EmitirComprobanteViewModel(ApiClient api, int paymentId) : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AllProperties = new(string.Empty);
    private ReceiptRequest? uncertain;

    public event PropertyChangedEventHandler? PropertyChanged;
    internal bool IsBusy { get; private set; }
    internal bool CanEdit => !IsBusy && uncertain is null;
    internal string? Notice { get; private set; }
    internal string ButtonText => uncertain is null ? "Emitir comprobante" : "Reintentar la emisión";

    internal static string Hint(ReceiptRequest data)
    {
        if (data.Serie.Trim().StartsWith("F", StringComparison.OrdinalIgnoreCase))
        {
            if (data.ReceptorTipoDocumento != "RUC" || !Regex.IsMatch(data.ReceptorNumeroDocumento.Trim(), "^[12][0-9]{10}$"))
                return "Para factura, el receptor debe indicar un RUC de 11 dígitos que empiece por 1 o 2.";
        }
        if (data.ReceptorTipoDocumento == "DNI" && !Regex.IsMatch(data.ReceptorNumeroDocumento.Trim(), "^[0-9]{8}$"))
            return "El DNI del receptor lleva 8 dígitos.";
        return "La API comprueba la serie, los datos del receptor y el RUC del titular al emitir.";
    }

    internal async Task<ReceiptItem?> IssueAsync(ReceiptRequest data)
    {
        if (IsBusy || !api.SignedIn) return null;
        IsBusy = true;
        Notice = "Emitiendo comprobante…";
        Notify();
        var request = uncertain ?? data;
        try
        {
            if (uncertain is not null && await api.ReceiptAsync(paymentId) is { } existing) return existing;
            var issued = await api.IssueReceiptAsync(paymentId, request);
            uncertain = null;
            return issued;
        }
        catch (Exception ex) when (ex is ApiError { Status: HttpStatusCode.Conflict } || CouldBeCommitted(ex))
        {
            try
            {
                var existing = await api.ReceiptAsync(paymentId);
                if (existing is not null) return existing;
                uncertain = CouldBeCommitted(ex) ? request : null;
                Notice = ex.Message;
            }
            catch (Exception)
            {
                uncertain = request;
                Notice = "El resultado sigue sin confirmar. Vuelve a consultar con Reintentar la emisión.";
            }
            return null;
        }
        catch (Exception ex)
        {
            if (ex is ApiError { Status: HttpStatusCode.BadRequest }) uncertain = null;
            Notice = ex.Message;
            return null;
        }
        finally
        {
            IsBusy = false;
            Notify();
        }
    }

    private static bool CouldBeCommitted(Exception ex) =>
        ex is IOException or TimeoutException or InvalidDataException || ex is ApiError error && (int)error.Status >= 500;

    private void Notify() => PropertyChanged?.Invoke(this, AllProperties);
}
