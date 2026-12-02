namespace ConectaServicios.Cliente;

internal sealed partial class HomePage
{
    private bool openingProductFilters;

    private async void ProductFiltersClicked(object? sender, EventArgs e)
    {
        if (openingProductFilters) return;
        openingProductFilters = true;
        try
        {
            var availability = productsInStock ? "Mostrar también agotados" : "Solo con existencias";
            var filter = await DisplayActionSheetAsync("Filtrar productos", "Volver", null,
                "Menor precio", "Mayor precio", "Cercanía", "Marca", "Radio de búsqueda", availability, "Limpiar filtros");
            switch (filter)
            {
                case "Menor precio": productOrder = "precio-asc"; break;
                case "Mayor precio": productOrder = "precio-desc"; break;
                case "Cercanía":
                    if (nearbyLocation is null && !await ToggleLocationAsync()) return;
                    productOrder = "cercania";
                    break;
                case "Marca":
                    var brand = await DisplayPromptAsync("Marca", "Escribe la marca, por ejemplo San Luis. Déjala vacía para mostrar todas.",
                        "Aplicar", "Volver", maxLength: 80, initialValue: productBrand ?? "");
                    if (brand is null) return;
                    productBrand = string.IsNullOrWhiteSpace(brand) ? null : brand.Trim();
                    break;
                case "Radio de búsqueda":
                    var range = await DisplayActionSheetAsync("Radio desde tu ubicación", "Volver", null, "Sin radio", "500 m", "1 km", "3 km", "5 km");
                    if (range is null or "Volver") return;
                    int? meters = range switch { "500 m" => 500, "1 km" => 1000, "3 km" => 3000, "5 km" => 5000, _ => null };
                    if (meters is not null && nearbyLocation is null && !await ToggleLocationAsync()) return;
                    productRadius = meters;
                    break;
                case "Limpiar filtros":
                    productOrder = productBrand = null;
                    productRadius = null;
                    comparedProduct = null;
                    productsInStock = false;
                    break;
                case "Mostrar también agotados": productsInStock = false; break;
                case "Solo con existencias": productsInStock = true; break;
                default: return;
            }
            await ReloadProductPageAsync();
        }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { openingProductFilters = false; }
    }

    private async Task CompareProductAsync(ProductItem item)
    {
        comparedProduct = item;
        productBrand = null;
        productCatalog.Query = "";
        productsInStock = true;
        if (nearbyLocation is null)
        {
            try { await ToggleLocationAsync(); }
            catch (InvalidOperationException) { /* La comparación por precio también funciona sin permiso. */ }
        }
        productOrder = nearbyLocation is null ? "precio-asc" : "cercania";
        section = MainSection.Explore;
        SelectView(HomeView.Products);
        changingQuery = true;
        query.Text = "";
        changingQuery = false;
        preserveCatalogOnReturn = true;
        while (Navigation.NavigationStack.LastOrDefault() is { } page && page != this)
            await Navigation.PopAsync(animated: false);
        await ReloadProductPageAsync();
    }

    private Task ReloadProductPageAsync()
    {
        productCatalog.Page = productCatalog.PageCount = 1;
        return ReloadAsync();
    }
}
