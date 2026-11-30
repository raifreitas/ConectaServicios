namespace ConectaServicios.Cliente;

internal sealed record PanelAccess(bool EsPrestador, CollaboratorBusiness[] Collaborations)
{
    internal bool CanOpen => EsPrestador || Collaborations.Length > 0;

    internal static async Task<PanelAccess> ReadAsync(ApiClient api, CancellationToken ct)
    {
        var account = api.AccountAsync(ct);
        var collaborations = api.CollaborationsAsync(ct);
        await Task.WhenAll(account, collaborations);
        return new((await account).EsPrestador, await collaborations);
    }
}
