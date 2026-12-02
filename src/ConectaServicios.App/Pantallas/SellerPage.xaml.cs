namespace ConectaServicios.Cliente;

internal sealed record SellerProductCard(string Name, string Price, ImageSource Photo, Command Open);

internal sealed partial class SellerPage : ContentPage
{
    private readonly ApiClient api;
    private readonly int businessId;
    private readonly ShoppingCart cart;
    private readonly Func<Task> showOrders;
    private readonly Func<Task> openSearch;
    private readonly Func<ProductItem, Task> compareProduct;
    private ProductItem[] allProducts = [];
    private string? selectedCategory;
    private bool loaded;

    internal SellerPage(ApiClient api, ProductItem source, ShoppingCart cart, Func<Task> showOrders, Func<Task> openSearch,
        Func<ProductItem, Task> compareProduct)
    {
        InitializeComponent();
        this.api = api;
        businessId = source.NegocioId;
        this.cart = cart;
        this.showOrders = showOrders;
        this.openSearch = openSearch;
        this.compareProduct = compareProduct;
        sellerName.Text = string.IsNullOrWhiteSpace(source.Negocio) ? $"Negocio #{businessId}" : Ui.DisplayText(source.Negocio);
        initial.Text = sellerName.Text[..1].ToUpperInvariant();
        sellerSales.Text = source.VentasNegocio > 0 ? $"{source.VentasNegocio} productos entregados" : "Tienda en ConectaServicios";
        logo.Source = api.ApiImage("negocios", businessId);
        sort.SelectedIndex = 0;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (loaded) return;
        loaded = true;
        try
        {
            var items = new List<ProductItem>();
            for (var page = 1; ; page++)
            {
                var result = await api.ProductsByBusinessAsync(businessId, default, page);
                items.AddRange(result.Items);
                if (result.Items.Length == 0 || items.Count >= result.Total) break;
            }
            allProducts = items.ToArray();
            BuildCategories();
            ShowProducts();
        }
        catch (Exception ex)
        {
            loaded = false;
            sectionTitle.Text = $"No se pudo cargar la tienda: {ex.Message}";
        }
    }

    private void BuildCategories()
    {
        categoryList.Children.Clear();
        AddCategory("Todos los productos", null, allProducts.Length);
        foreach (var group in allProducts.GroupBy(p => p.Categoria ?? "Otros").OrderBy(g => g.Key))
            AddCategory(Ui.DisplayText(group.Key), group.Key, group.Count());
    }

    private void AddCategory(string title, string? category, int count)
    {
        var button = new Button
        {
            Text = $"{title}  ·  {count}",
            BackgroundColor = Ui.Surface,
            TextColor = Ui.Teal,
            BorderColor = Ui.Line,
            BorderWidth = 1,
            HorizontalOptions = LayoutOptions.Fill
        };
        button.Clicked += (_, _) =>
        {
            selectedCategory = category;
            ShowHome();
        };
        categoryList.Children.Add(button);
    }

    private void ShowProducts()
    {
        sectionTitle.Text = selectedCategory is null ? "Productos del vendedor" : Ui.DisplayText(selectedCategory);
        IEnumerable<ProductItem> filtered = allProducts;
        if (selectedCategory is not null) filtered = filtered.Where(p => p.Categoria == selectedCategory);
        filtered = sort.SelectedIndex switch
        {
            1 => filtered.OrderBy(p => p.Precio).ThenBy(p => p.Nombre),
            2 => filtered.OrderByDescending(p => p.Precio).ThenBy(p => p.Nombre),
            3 => filtered.OrderBy(p => p.Nombre),
            _ => filtered.OrderByDescending(p => p.Ventas).ThenBy(p => p.ProductoId)
        };
        var visible = filtered.ToArray();
        var featuredProduct = visible.FirstOrDefault();
        featured.IsVisible = featuredProduct is not null;
        if (featuredProduct is not null)
        {
            featuredName.Text = Ui.DisplayText(featuredProduct.Nombre);
            featuredPrice.Text = Ui.Price(featuredProduct.Precio);
            featuredPhoto.Source = api.ApiImage("productos", featuredProduct.ProductoId);
            featured.GestureRecognizers.Clear();
            featured.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await OpenProductAsync(featuredProduct)) });
        }
        products.ItemsSource = visible.Select(p => new SellerProductCard(Ui.DisplayText(p.Nombre), Ui.Price(p.Precio),
            api.ApiImage("productos", p.ProductoId), new Command(async () => await OpenProductAsync(p)))).ToArray();
    }

    private Task OpenProductAsync(ProductItem product) =>
        Navigation.PushAsync(new ProductDetailPage(api, product, cart, showOrders, openSearch, compareProduct));

    private void ShowHome()
    {
        productControls.IsVisible = products.IsVisible = true;
        categoryPanel.IsVisible = false;
        homeTab.FontAttributes = FontAttributes.Bold;
        categoriesTab.FontAttributes = FontAttributes.None;
        ShowProducts();
    }

    private void HomeClicked(object sender, EventArgs e) => ShowHome();
    private void CategoriesClicked(object sender, EventArgs e)
    {
        productControls.IsVisible = products.IsVisible = false;
        categoryPanel.IsVisible = true;
        homeTab.FontAttributes = FontAttributes.None;
        categoriesTab.FontAttributes = FontAttributes.Bold;
    }
    private void SortChanged(object sender, EventArgs e)
    {
        if (loaded && allProducts.Length > 0) ShowProducts();
    }
}
