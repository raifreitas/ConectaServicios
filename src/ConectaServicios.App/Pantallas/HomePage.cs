namespace ConectaServicios.Cliente;

internal sealed class HomePage : ContentPage
{
    private enum HomeView { Services, Products, Bookings, Orders }

    private sealed class CatalogState
    {
        public string Query { get; set; } = "";
        public int Page { get; set; } = 1;
        public int PageCount { get; set; } = 1;
    }

    private readonly ApiClient api;
    private readonly Button session = Ui.Action("Ingresar", false);
    private readonly Button register = Ui.Action("Crear cuenta", false);
    private readonly Button catalog = Ui.Action("Servicios");
    private readonly Button products = Ui.Action("Productos", false);
    private readonly Button bookings = Ui.Action("Mis reservas", false);
    private readonly Button orders = Ui.Action("Mis pedidos", false);
    private readonly Button panel = Ui.Action("Panel del prestador", false);
    private readonly Button refresh = Ui.Action("Actualizar", false);
    private readonly Button previousPage = Ui.Action("Anterior", false);
    private readonly Button nextPage = Ui.Action("Siguiente", false);
    private readonly Label pageInfo = Ui.Text("Página 1 de 1", 14, Ui.Muted);
    private readonly HorizontalStackLayout pagination = new() { Spacing = 8 };
    private readonly Entry query = Ui.Field("Buscar servicios");
    private readonly Grid search;
    private readonly Label title = Ui.Text("Encuentra un servicio", 30, bold: true);
    private readonly Label status = Ui.Status();
    private readonly CollectionView list = new() { SelectionMode = SelectionMode.None };
    private readonly CatalogState serviceCatalog = new();
    private readonly CatalogState productCatalog = new();
    private CancellationTokenSource? activeRequest;
    private HomeView activeView = HomeView.Services;
    private bool navigating;
    private int panelSession = -1;
    private bool canOpenPanel;

    private CatalogState CurrentCatalog => activeView == HomeView.Products ? productCatalog : serviceCatalog;
    private bool IsPersonalView => activeView is HomeView.Bookings or HomeView.Orders;

    public HomePage(ApiClient api)
    {
        this.api = api;
        panel.IsVisible = false;
        Title = "ConectaServicios";
        NavigationPage.SetHasNavigationBar(this, false);
        BackgroundColor = Ui.Paper;

        var heading = new FlexLayout
        {
            BackgroundColor = Ui.Teal, Padding = new Thickness(22, 12),
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            JustifyContent = Microsoft.Maui.Layouts.FlexJustify.SpaceBetween
        };
        heading.Children.Add(new VerticalStackLayout { Margin = new Thickness(0, 0, 12, 6), Children = {
            Ui.Text("ConectaServicios", 24, Colors.White, true), Ui.Text("Iquitos, Perú", 14, Ui.Mint)
        } });
        heading.Children.Add(new HorizontalStackLayout { Spacing = 8, Children = { session, register } });
        var tabs = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var tab in new[] { catalog, products, bookings, orders, panel })
        {
            tab.Margin = new Thickness(0, 0, 8, 4);
            tabs.Children.Add(tab);
        }
        pagination.Children.Add(previousPage);
        pagination.Children.Add(pageInfo);
        pagination.Children.Add(nextPage);
        query.MaxLength = 150;
        query.ReturnType = ReturnType.Search;
        var find = Ui.Action("Buscar");
        search = new Grid { ColumnSpacing = 8, ColumnDefinitions = {
            new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)
        } };
        search.Add(query); search.Add(find, 1);
        var titleRow = new Grid { ColumnDefinitions = {
            new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)
        } };
        titleRow.Add(title); titleRow.Add(refresh, 1);

        var tools = new VerticalStackLayout { Spacing = 12, Children = { tabs, titleRow, search, pagination, status } };
        var body = new Grid { Padding = new Thickness(22, 15, 22, 8), RowSpacing = 12,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        body.Add(tools); body.Add(list, 0, 1);
        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        root.Add(heading); root.Add(body, 0, 1);
        Content = root;
        session.Clicked += async (_, _) => await SessionAsync();
        register.Clicked += async (_, _) =>
        {
            if (navigating || api.SignedIn) return;
            await LoginAsync(startInRegistrationMode: true);
            await ReloadAsync();
        };
        catalog.Clicked += async (_, _) => { SelectView(HomeView.Services); await ReloadAsync(); };
        products.Clicked += async (_, _) => { SelectView(HomeView.Products); await ReloadAsync(); };
        bookings.Clicked += async (_, _) => await ShowPersonalAsync(HomeView.Bookings);
        orders.Clicked += async (_, _) => await ShowPersonalAsync(HomeView.Orders);
        panel.Clicked += async (_, _) =>
        {
            if (navigating || !panel.IsVisible || !api.SignedIn || panelSession != api.SessionVersion) return;
            navigating = true;
            try { await Navigation.PushAsync(new PanelPrestadorPage(api)); }
            finally { navigating = false; }
        };
        find.Clicked += async (_, _) => await SearchAsync();
        refresh.Clicked += async (_, _) => await ReloadAsync();
        query.Completed += async (_, _) => await SearchAsync();
        previousPage.Clicked += async (_, _) => await MovePageAsync(-1);
        nextPage.Clicked += async (_, _) => await MovePageAsync(1);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!navigating) await ReloadAsync();
        else await RefreshPanelAccessAsync(default);
    }

    protected override void OnDisappearing()
    {
        activeRequest?.Cancel();
        base.OnDisappearing();
    }

    private async Task<bool> LoginAsync(bool startInRegistrationMode = false)
    {
        if (navigating) return false;
        navigating = true;
        try { return await AccountPage.ShowAsync(Navigation, api, startInRegistrationMode); }
        finally { navigating = false; }
    }

    private async Task SessionAsync()
    {
        if (api.SignedIn)
        {
            api.SignOut();
            if (IsPersonalView) SelectView(HomeView.Services);
        }
        else await LoginAsync();
        await ReloadAsync();
    }

    private async Task ShowPersonalAsync(HomeView view)
    {
        if (navigating) return;
        if (api.SignedIn || await LoginAsync()) SelectView(view);
        await ReloadAsync();
    }

    private void SelectView(HomeView view)
    {
        if (activeView == view) return;
        activeView = view;
        if (!IsPersonalView) query.Text = CurrentCatalog.Query;
    }

    private async Task SearchAsync()
    {
        var current = CurrentCatalog;
        current.Query = query.Text?.Trim() ?? "";
        current.Page = 1;
        current.PageCount = 1;
        await ReloadAsync();
    }

    private async Task MovePageAsync(int offset)
    {
        var current = CurrentCatalog;
        int page = current.Page + offset;
        if (page < 1 || page > current.PageCount) return;
        current.Page = page;
        await ReloadAsync();
    }

    private void UpdateHeader()
    {
        bool viewingProducts = activeView == HomeView.Products;
        bool personal = IsPersonalView;
        var current = CurrentCatalog;
        session.Text = api.SignedIn ? "Cerrar sesión" : "Ingresar";
        register.IsVisible = !api.SignedIn && !personal;
        panel.IsVisible = api.SignedIn && panelSession == api.SessionVersion && canOpenPanel;
        title.Text = activeView switch
        {
            HomeView.Products => "Encuentra un producto",
            HomeView.Bookings => "Mis reservas",
            HomeView.Orders => "Mis pedidos",
            _ => "Encuentra un servicio"
        };
        query.Placeholder = viewingProducts ? "Buscar por nombre de producto" : "Nombre del servicio, negocio o categoría";
        SemanticProperties.SetDescription(query, viewingProducts ? "Buscar productos" : "Buscar servicios");
        refresh.IsVisible = personal;
        search.IsVisible = !personal;
        pagination.IsVisible = !personal && current.PageCount > 1;
        previousPage.IsEnabled = current.Page > 1;
        nextPage.IsEnabled = current.Page < current.PageCount;
        pageInfo.Text = $"Página {current.Page} de {current.PageCount}";
        SetSelected(catalog, activeView == HomeView.Services);
        SetSelected(products, viewingProducts);
        SetSelected(bookings, activeView == HomeView.Bookings);
        SetSelected(orders, activeView == HomeView.Orders);
    }

    private static void SetSelected(Button button, bool selected)
    {
        button.BackgroundColor = selected ? Ui.Teal : Colors.White;
        button.TextColor = selected ? Colors.White : Ui.Teal;
    }

    private async Task ReloadAsync()
    {
        activeRequest?.Cancel();
        using var request = new CancellationTokenSource();
        activeRequest = request;
        UpdateHeader();
        list.ItemsSource = null;
        Ui.Announce(status, "Cargando…");
        try
        {
            if (activeView == HomeView.Bookings)
            {
                var items = await api.MyBookingsAsync(request.Token);
                var payments = items.Length > 0 ? await LoadPaymentsAsync(request.Token) : [];
                request.Token.ThrowIfCancellationRequested();
                list.ItemTemplate = new DataTemplate(() => new RecordRow<Booking>(item => BookingView(item, payments)));
                list.ItemsSource = items;
                ShowListStatus(items.Length, payments, "Todavía no tienes reservas. Elige un servicio para comenzar.");
            }
            else if (activeView == HomeView.Orders)
            {
                var items = await api.MyOrdersAsync(request.Token);
                var payments = items.Length > 0 ? await LoadPaymentsAsync(request.Token) : [];
                request.Token.ThrowIfCancellationRequested();
                list.ItemTemplate = new DataTemplate(() => new RecordRow<OrderItem>(item => OrderView(item, payments)));
                list.ItemsSource = items;
                ShowListStatus(items.Length, payments, "Todavía no tienes pedidos. Elige un producto para comenzar.");
            }
            else if (activeView == HomeView.Products)
            {
                var page = await api.SearchProductsAsync(productCatalog.Query, productCatalog.Page, request.Token);
                request.Token.ThrowIfCancellationRequested();
                ShowCatalogPage(productCatalog, page.Items, page.Total, page.Pagina, ApiClient.ProductPageSize, "producto", ProductView);
            }
            else
            {
                var page = await api.SearchAsync(serviceCatalog.Query, serviceCatalog.Page, request.Token);
                request.Token.ThrowIfCancellationRequested();
                ShowCatalogPage(serviceCatalog, page.Items, page.Total, page.Pagina, page.TamanoPagina, "servicio", ServiceView);
            }
            await RefreshPanelAccessAsync(request.Token);
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex) { UpdateHeader(); Ui.Announce(status, ex.Message, true); }
        finally { if (ReferenceEquals(activeRequest, request)) activeRequest = null; }
    }

    private async Task RefreshPanelAccessAsync(CancellationToken ct)
    {
        int currentSession = api.SessionVersion;
        if (!api.SignedIn || panelSession == currentSession) return;
        try
        {
            var access = await PanelAccess.ReadAsync(api, ct);
            if (ct.IsCancellationRequested || currentSession != api.SessionVersion) return;
            canOpenPanel = access.CanOpen;
            panelSession = currentSession;
            UpdateHeader();
        }
        catch (Exception) { if (currentSession != api.SessionVersion) UpdateHeader(); }
    }

    private void ShowCatalogPage<T>(CatalogState current, T[] items, int total, int page, int pageSize, string noun, Func<T, View> render)
    {
        current.Page = page;
        current.PageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
        UpdateHeader();
        list.ItemTemplate = new DataTemplate(() => new RecordRow<T>(render));
        list.ItemsSource = items;
        var countLabel = total == 1 ? noun : noun + "s";
        Ui.Announce(status, total == 0 ? $"No encontramos {countLabel}. Prueba con otra búsqueda."
            : $"{total} {countLabel} · página {page} de {current.PageCount}");
    }

    private View ServiceView(ServiceItem item)
    {
        var open = Ui.Action("Ver horarios", false);
        SemanticProperties.SetDescription(open, $"Ver horarios de {item.Nombre}");
        open.Clicked += async (_, _) =>
        {
            if (navigating) return;
            navigating = true;
            try { await Navigation.PushAsync(new ServicePage(api, item, () => SelectView(HomeView.Bookings))); }
            finally { navigating = false; }
        };
        var card = new Grid { ColumnSpacing = 12, RowSpacing = 8, ColumnDefinitions = {
            new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)
        }, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) } };
        card.Add(new VerticalStackLayout { Spacing = 2, Children = {
            Ui.Text(item.Categoria, 13, Ui.Teal, true), Ui.Text(item.Nombre, 21, bold: true), Ui.Text(item.Negocio, 15, Ui.Muted)
        } });
        card.Add(Ui.Text(Ui.Price(item.Precio), 20, bold: true), 1);
        card.Add(Ui.Text($"{item.DuracionMinutos} min", 15, Ui.Muted), 0, 1);
        card.Add(open, 1, 1);
        return Ui.Card(card);
    }

    private View ProductView(ProductItem item)
    {
        var description = new VerticalStackLayout { Spacing = 4 };
        description.Children.Add(Ui.Text(item.Nombre, 21, bold: true));
        if (!string.IsNullOrWhiteSpace(item.Descripcion))
            description.Children.Add(Ui.Text(item.Descripcion, 15, Ui.Muted));

        var availability = ProductAvailability(item);
        description.Children.Add(Ui.Text(availability, 15, availability == "Agotado" ? Ui.Muted : Ui.Teal, true));

        var open = Ui.Action("Ver producto", false);
        SemanticProperties.SetDescription(open, $"Ver producto {item.Nombre}");
        open.Clicked += async (_, _) => await ShowProductAsync(item);
        var card = new Grid { ColumnSpacing = 12, ColumnDefinitions = {
            new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)
        } };
        card.Add(description);
        card.Add(new VerticalStackLayout { Spacing = 8, Children = {
            Ui.Text(Ui.Price(item.Precio), 20, bold: true), open
        } }, 1);
        return Ui.Card(card);
    }

    private static string ProductAvailability(ProductItem item) => !item.ControlaStock ? "Disponible" : item.StockDisponible switch
    {
        > 1 => $"{item.StockDisponible} unidades disponibles",
        1 => "1 unidad disponible",
        _ => "Agotado"
    };

    private async Task ShowProductAsync(ProductItem item)
    {
        if (navigating) return;
        navigating = true;
        try
        {
            var details = $"{Ui.Price(item.Precio)}\n{ProductAvailability(item)}";
            if (!string.IsNullOrWhiteSpace(item.Descripcion)) details += $"\n\n{item.Descripcion}";

            while (!api.SignedIn)
            {
                if (!await DisplayAlertAsync(item.Nombre, details, "Crear cuenta", "Volver")) return;
                await AccountPage.ShowAsync(Navigation, api, startInRegistrationMode: true);
                UpdateHeader();
                await RefreshPanelAccessAsync(default);
            }
            if (item.MaximumOrderQuantity == 0)
            {
                await DisplayAlertAsync(item.Nombre, details, "Volver");
                return;
            }
            if (await DisplayAlertAsync(item.Nombre, details, "Pedir producto", "Volver"))
                await Navigation.PushAsync(new ConfirmarPedidoPage(api, item, ProductAvailability(item), () => SelectView(HomeView.Orders)));
        }
        finally { navigating = false; }
    }

    private async Task<PaymentItem[]?> LoadPaymentsAsync(CancellationToken ct)
    {
        try { return await api.PaymentsAsync(ct); }
        catch (Exception) when (!ct.IsCancellationRequested && api.SignedIn) { return null; }
    }

    private void ShowListStatus(int count, PaymentItem[]? payments, string empty) =>
        Ui.Announce(status, count == 0 ? empty : payments is null ? "No se pudo consultar el pago. Pulsa Actualizar para intentarlo de nuevo." : null);

    private View BookingView(Booking item, PaymentItem[]? payments)
    {
        return Ui.Card(new VerticalStackLayout { Spacing = 4, Children =
        {
            Ui.Text($"Reserva #{item.ReservaId}  ·  {item.Estado}", 14, Ui.Teal, true),
            Ui.Text(item.Servicio, 21, bold: true),
            Ui.Text($"{Ui.Day(item.InicioUtc)}, {Ui.Hour(item.InicioUtc)} (hora de Perú)"),
            Ui.Text($"{item.Profesional}  ·  {item.Sede}", 15, Ui.Muted),
            Ui.Text("Precio acordado  " + Ui.Price(item.PrecioAcordado), 15, bold: true),
            PaymentActions(PaymentOrigin.From(item), Ui.BookingProgress(item.Estado), payments)
        } });
    }

    private View OrderView(OrderItem item, PaymentItem[]? payments) => Ui.Card(new VerticalStackLayout { Spacing = 4, Children =
    {
        Ui.Text($"Pedido #{item.ReservaProductoId}  ·  {item.Estado}", 20, Ui.Teal, true),
        Ui.Text($"{Ui.Day(item.FechaReservaUtc)}, {Ui.Hour(item.FechaReservaUtc)} (hora de Perú)", 15, Ui.Muted),
        Ui.Text("Total  " + Ui.Price(item.Total), 16, bold: true),
        PaymentActions(PaymentOrigin.From(item), Ui.OrderProgress(item.Estado), payments)
    } });

    private View PaymentActions(PaymentOrigin origin, string progress, PaymentItem[]? payments)
    {
        var actions = new VerticalStackLayout { Spacing = 5, Children = { Ui.Text(progress, 15, Ui.Muted) } };
        if (payments is null) return actions;

        var payment = origin.Find(payments);
        if (payment is not null) actions.Children.Add(Ui.Text(PaymentOrigin.PaymentStatus(payment), 15, Ui.Teal, true));
        var caption = payment switch
        {
            null when origin.CanPay => "Pagar",
            { Estado: "PENDIENTE", Simulado: true } when origin.CanPay => "Continuar pago",
            { Estado: "RECHAZADO" } when origin.CanPay => "Nuevo intento",
            not null => "Ver pago",
            _ => null
        };
        if (caption is null) return actions;

        var button = Ui.Action(caption, origin.CanPay && caption != "Ver pago");
        button.HorizontalOptions = LayoutOptions.Start;
        SemanticProperties.SetDescription(button, $"{caption} · {origin.Title}");
        button.Clicked += async (_, _) => await OpenPaymentAsync(origin);
        actions.Children.Add(button);
        return actions;
    }

    private async Task OpenPaymentAsync(PaymentOrigin origin)
    {
        if (navigating) return;
        if (!api.SignedIn && !await LoginAsync()) return;
        navigating = true;
        try { await Navigation.PushAsync(new PagoPage(api, origin)); }
        finally { navigating = false; }
    }
}
