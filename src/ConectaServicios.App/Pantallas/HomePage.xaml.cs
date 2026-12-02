namespace ConectaServicios.Cliente;

internal sealed record SearchSuggestion(string Display, string Query);

internal sealed partial class HomePage : ContentPage
{
    private enum HomeView { Services, Products, Bookings, Orders }
    private enum MainSection { Home, Explore, Activity, Account }
    private MainSection section = MainSection.Home;
    private HomeView lastCatalog = HomeView.Services;

    private sealed class CatalogState
    {
        public string Query { get; set; } = "";
        public int Page { get; set; } = 1;
        public int PageCount { get; set; } = 1;
    }

    private readonly ApiClient api;
    private readonly ShoppingCart cart = new();
    private readonly CatalogState serviceCatalog = new();
    private readonly CatalogState productCatalog = new();
    private CancellationTokenSource? activeRequest;
    private HomeView activeView = HomeView.Services;
    private bool navigating;
    private int catalogSession = -1;
    private int panelSession = -1;
    private bool canOpenPanel;
    private bool openingAccountSheet;
    private bool searching;
    private bool changingQuery;
    private bool closingSearch;
    private bool preserveCatalogOnReturn;
    private CancellationTokenSource? suggestionRequest;
    private Location? nearbyLocation;
    private string? productOrder;
    private string? productBrand;
    private ProductItem? comparedProduct;
    private int? productRadius;
    private bool productsInStock;

    private CatalogState CurrentCatalog => activeView == HomeView.Products ? productCatalog : serviceCatalog;
    private bool IsPersonalView => activeView is HomeView.Bookings or HomeView.Orders;

    public HomePage(ApiClient api)
    {
        this.api = api;
        InitializeComponent();
        cart.Changed+=UpdateNavigation;
        management.Clicked += async (_, _) => await OpenManagementAsync();
        payments.Clicked += async (_, _) => await new GestionApp(api, Navigation).Payments();
        mapButton.Clicked += async (_, _) => await OpenMapAsync();
        panel.IsVisible = false;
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
        query.Focused += (_, _) => { if (closingSearch) return; if (section is MainSection.Activity or MainSection.Account) { section = MainSection.Home; activeView = lastCatalog; } searching = true; UpdateHeader(); _ = LoadSuggestionsAsync(); };
        query.TextChanged += (_, _) => { if (!changingQuery && searching) _ = LoadSuggestionsAsync(); };
        previousPage.Clicked += async (_, _) => await MovePageAsync(-1);
        nextPage.Clicked += async (_, _) => await MovePageAsync(1);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (preserveCatalogOnReturn && !IsPersonalView && section is MainSection.Home or MainSection.Explore)
        {
            preserveCatalogOnReturn = false;
            await RefreshPanelAccessAsync(default);
            return;
        }
        preserveCatalogOnReturn = false;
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
        bool wasAccount = section == MainSection.Account;
        if (api.SignedIn)
        {
            api.SignOut();
            if (IsPersonalView) SelectView(HomeView.Services);
        }
        else await LoginAsync();
        if (wasAccount) section = MainSection.Account;
        await ReloadAsync();
    }

    private async Task<bool> LoginFromAvatarAsync(bool startInRegistrationMode)
    {
        bool signedIn = await LoginAsync(startInRegistrationMode);
        if (signedIn) await ReloadAsync();
        return signedIn;
    }

    private async Task ShowPersonalAsync(HomeView view)
    {
        if (navigating) return;
        if (api.SignedIn || await LoginAsync()) { section = MainSection.Activity; SelectView(view); }
        await ReloadAsync();
    }

    private void SelectView(HomeView view)
    {
        if (view is HomeView.Bookings or HomeView.Orders) section = MainSection.Activity;
        else { lastCatalog = view; if (section is MainSection.Activity or MainSection.Account) section = MainSection.Home; }
        if (activeView == view) return;
        activeView = view;
        if (!IsPersonalView) { changingQuery=true; query.Text = CurrentCatalog.Query; changingQuery=false; }
    }

    private async Task SearchAsync()
    {
        searching=false;
        suggestionRequest?.Cancel();
        section = MainSection.Explore;
        if (IsPersonalView) activeView = lastCatalog;
        var current = CurrentCatalog;
        current.Query = query.Text?.Trim() ?? "";
        if (activeView == HomeView.Products) comparedProduct = null;
        current.Page = 1;
        current.PageCount = 1;
        await ReloadAsync();
    }

    private async Task OpenMapAsync()
    {
        if (navigating) return;
        navigating = true;
        try { await Navigation.PushAsync(new MapaPage(api, CurrentCatalog.Query, activeView == HomeView.Products ? comparedProduct : null)); }
        catch (Exception ex) { Ui.Announce(status, $"No se pudo abrir el mapa. {ex.Message}", true); }
        finally { navigating = false; }
    }
    private async Task<bool> ToggleLocationAsync()
    {
#if ANDROID
        const string locationHelp = "En Ajustes de Android, permite que ConectaServicios use tu ubicación mientras la app esté abierta.";
#else
        const string locationHelp = "En Configuración de Windows, activa los servicios y permisos de ubicación.";
#endif
        if (nearbyLocation is not null)
        {
            nearbyLocation = null;
            UpdateHeader();
            if(searching) await LoadSuggestionsAsync();
            return false;
        }
        try
        {
            var found=await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Best,TimeSpan.FromSeconds(12)));
            if(found is null) throw new InvalidOperationException($"No se pudo obtener la ubicación. {locationHelp}");
            nearbyLocation=found;
            UpdateHeader();
            if(searching) await LoadSuggestionsAsync();
            return true;
        }
        catch(Exception ex) when(ex is FeatureNotSupportedException or FeatureNotEnabledException or PermissionException)
        { throw new InvalidOperationException(locationHelp, ex); }
    }
    private async Task LoadSuggestionsAsync()
    {
        suggestionRequest?.Cancel();
        string term=query.Text?.Trim() ?? "";
        int currentSession = api.SessionVersion;
        suggestions.ItemsSource=null;
        searchHint.Text=term.Length==0 ? "Escribe un servicio, producto o negocio." : "Buscando sugerencias…";
        if(term.Length==0) return;
        using var request = new CancellationTokenSource();
        suggestionRequest = request;
        try
        {
            await Task.Delay(300,request.Token);
            SearchSuggestion[] found;
            if(activeView==HomeView.Products)
            {
                var result=await api.SearchProductsAsync(term,1,request.Token,nearbyLocation);
                found=result.Items.Select(x=>new SearchSuggestion($"◇  {x.Nombre}",x.Nombre)).ToArray();
            }
            else
            {
                var result=await api.SearchAsync(term,1,request.Token,nearbyLocation);
                found=result.Items.Select(x=>new SearchSuggestion($"✦  {x.Nombre} · {x.Negocio}",x.Nombre)).ToArray();
            }
            request.Token.ThrowIfCancellationRequested();
            if(!searching || currentSession != api.SessionVersion) return;
            suggestions.ItemsSource=found;
            searchHint.Text=found.Length==0 ? "Sin sugerencias. Pulsa buscar para ver todos los resultados." : $"{found.Length} sugerencias · toca una para buscar";
        }
        catch(OperationCanceledException) { }
        catch(Exception) { if(!request.IsCancellationRequested) searchHint.Text="No se pudieron cargar las sugerencias. Pulsa buscar para intentarlo."; }
        finally { if(ReferenceEquals(suggestionRequest,request)) suggestionRequest=null; }
    }
    private async void SuggestionSelected(object sender,SelectionChangedEventArgs e)
    {
        if(e.CurrentSelection.FirstOrDefault() is not SearchSuggestion selected) return;
        suggestions.SelectedItem=null;
        changingQuery=true; query.Text=selected.Query; changingQuery=false;
        query.Unfocus();
        await SearchAsync();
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
        bool personal = section == MainSection.Activity;
        bool account = section == MainSection.Account;
        var current = CurrentCatalog;
        session.Text = api.SignedIn ? "Cerrar sesión" : "Ingresar";
        register.IsVisible = !api.SignedIn;
        management.IsVisible = api.SignedIn;
        payments.IsVisible = api.SignedIn;
        accountHint.Text = api.SignedIn ? "Consulta tus datos, direcciones y opciones de gestión." : "Ingresa para gestionar tus reservas, pedidos y datos.";
        accountHeading.Text = api.SignedIn ? "Mi cuenta" : "Bienvenido a ConectaServicios";
        panel.IsVisible = api.SignedIn && panelSession == api.SessionVersion && canOpenPanel;
        title.Text = account ? "Cuenta" : personal ? "Mi actividad" : activeView switch
        {
            HomeView.Products => "Productos en Iquitos",
            HomeView.Bookings => "Mis reservas",
            HomeView.Orders => "Mis pedidos",
            _ => section == MainSection.Explore ? "Explora servicios" : "Servicios en Iquitos"
        };
        query.Placeholder = viewingProducts ? "Buscar productos" : "Buscar servicios o negocios";
        SemanticProperties.SetDescription(query, viewingProducts ? "Buscar productos" : "Buscar servicios");
        refresh.IsVisible = personal;
        catalogTabs.IsVisible = !personal && !account && !searching;
        activityTabs.IsVisible = personal;
        accountContent.IsVisible = account;
        searchPanel.IsVisible=searching && !personal && !account;
        searchBack.IsVisible = searchPanel.IsVisible;
        avatar.IsVisible = !searchPanel.IsVisible;
        activityShortcut.IsVisible = !searchPanel.IsVisible;
        bottomNavigation.IsVisible = !searchPanel.IsVisible;
        pageHeading.IsVisible = !searchPanel.IsVisible;
        list.IsVisible = !account && !searchPanel.IsVisible;
        title.IsVisible=!searchPanel.IsVisible;
        if(searchPanel.IsVisible) status.IsVisible=false;
        mapButton.IsVisible = !personal && !account && !searchPanel.IsVisible;
        productFilters.IsVisible = viewingProducts && !personal && !account && !searchPanel.IsVisible;
        productFilters.Text = productOrder is not null || productBrand is not null || comparedProduct is not null || productRadius is not null || productsInStock
            ? "Filtros activos" : "Filtros";
        if (productFilters.IsVisible && comparedProduct is not null) title.Text = "Ofertas del mismo producto";
        pagination.IsVisible = !personal && !account && !searchPanel.IsVisible && current.PageCount > 1;
        UpdateNavigation();
        previousPage.IsEnabled = current.Page > 1;
        nextPage.IsEnabled = current.Page < current.PageCount;
        pageInfo.Text = $"Página {current.Page} de {current.PageCount}";
        SetSelected(catalog, activeView == HomeView.Services, compact: true);
        SetSelected(products, viewingProducts, compact: true);
        serviceUnderline.IsVisible = activeView == HomeView.Services;
        productUnderline.IsVisible = viewingProducts;
        SetSelected(bookings, activeView == HomeView.Bookings);
        SetSelected(orders, activeView == HomeView.Orders);
    }
    internal void RefreshTheme() => UpdateHeader();

    private static void SetSelected(Button button, bool selected, bool compact = false)
    {
        button.BackgroundColor = compact ? Colors.Transparent : selected ? Ui.Teal : Ui.Surface;
        button.TextColor = compact ? Ui.Ink : selected ? Ui.OnPrimary : Ui.Teal;
        button.FontAttributes = compact && selected ? FontAttributes.Bold : FontAttributes.None;
    }

    private async void HomeClicked(object sender, EventArgs e)
    {
        searching=false; section = MainSection.Home; activeView = HomeView.Services; await ReloadAsync();
    }
    private async void SearchBackClicked(object sender, EventArgs e)
    {
        closingSearch = true;
        searching = false;
        suggestionRequest?.Cancel();
        query.Unfocus();
        try { await ReloadAsync(); }
        finally { closingSearch = false; }
    }
    private async void CartClicked(object sender, EventArgs e) => await Navigation.PushAsync(new CartPage(api, cart, ShowOrdersAfterCheckoutAsync));

    private Task ShowOrdersAfterCheckoutAsync() => ReturnToActivityAsync(HomeView.Orders);

    private int? recentBookingId;

    private async Task ShowBookingAfterRequestAsync(Booking booking)
    {
        recentBookingId = booking.ReservaId;
        await ReturnToActivityAsync(HomeView.Bookings);
    }

    private async Task ReturnToActivityAsync(HomeView view)
    {
        SelectView(view);
        while (Navigation.NavigationStack.Contains(this) && Navigation.NavigationStack.LastOrDefault() != this)
            await Navigation.PopAsync(animated: false);
    }
    private async void ActivityClicked(object sender, EventArgs e) => await ShowPersonalAsync(HomeView.Bookings);
    private async void OrdersClicked(object sender, EventArgs e) => await ShowPersonalAsync(HomeView.Orders);
    private async Task OpenAccountAsync()
    {
        searching = false;
        section = MainSection.Account;
        await ReloadAsync();
    }

    private async Task OpenManagementAsync()
    {
        if (navigating || !api.SignedIn) return;
        navigating = true;
        try { await new GestionApp(api, Navigation).OpenAsync(); }
        catch (Exception ex) { Ui.Announce(status, ex.Message, true); }
        finally { navigating = false; }
    }

    private async void AvatarClicked(object sender, EventArgs e) => await ShowAccountOptionsAsync(false);

    private async Task ShowAccountOptionsAsync(bool sellerMode)
    {
        if (openingAccountSheet || Navigation.ModalStack.Count > 0) return;
        openingAccountSheet = true;
        try
        {
            await Navigation.PushModalAsync(new AccountOptionsPage(api, Navigation, async register =>
            {
                if (sellerMode) await ReturnToClientAsync();
                return await LoginFromAvatarAsync(register);
            }, async () =>
            {
                if (sellerMode) await ReturnToClientAsync();
                await OpenAccountAsync();
            }, OpenManagementAsync, ToggleLocationAsync, nearbyLocation is not null, sellerMode,
                sellerMode ? ReturnToClientAsync : OpenSellerModeAsync));
        }
        finally { openingAccountSheet = false; }
    }

    private Task OpenSellerModeAsync() =>
        new GestionApp(api, Navigation).OpenSellerAsync(() => ShowAccountOptionsAsync(true));

    private async Task ReturnToClientAsync()
    {
        while (Navigation.NavigationStack.Contains(this) && Navigation.NavigationStack.LastOrDefault() != this)
            await Navigation.PopAsync(animated: false);
    }
    private void UpdateNavigation()
    {
        exploreLabel.Text=cart.Count>0 ? $"Carrito ({cart.Count})" : "Carrito";
        var labels = new[] { homeLabel, exploreLabel, activityLabel, accountLabel };
        var backgrounds = new[] { homeNav, exploreNav, activityNav, accountNav };
        var icons = new[] { homeIcon, exploreIcon, activityIcon, accountIcon };
        for (int i = 0; i < labels.Length; i++)
        {
            bool selected = i switch { 0 => section == MainSection.Home, 1 => false,
                2 => section == MainSection.Activity && activeView == HomeView.Bookings,
                _ => section == MainSection.Activity && activeView == HomeView.Orders };
            labels[i].TextColor = selected ? Ui.Teal : Ui.Muted;
            labels[i].FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
            icons[i].Stroke = selected ? Ui.Teal : Ui.Muted;
            backgrounds[i].BackgroundColor = Colors.Transparent;
        }
    }

    private async Task ReloadAsync()
    {
        activeRequest?.Cancel();
        using var request = new CancellationTokenSource();
        activeRequest = request;
        int currentSession = api.SessionVersion;
        if (catalogSession != currentSession)
        {
            catalogSession = currentSession;
            serviceCatalog.Page = productCatalog.Page = 1;
            serviceCatalog.PageCount = productCatalog.PageCount = 1;
            suggestionRequest?.Cancel();
            suggestions.ItemsSource = null;
        }
        UpdateHeader();
        list.ItemsSource = null;
        Ui.Announce(status, "Cargando…");
        try
        {
            if (section == MainSection.Account)
            {
                Ui.Announce(status, null);
                await RefreshPanelAccessAsync(request.Token);
                return;
            }
            if (activeView == HomeView.Bookings)
            {
                list.ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical);
                list.ItemTemplate = (DataTemplate)Application.Current!.Resources["RecordTemplate"];
                var items = await api.MyBookingsAsync(request.Token);
                var payments = items.Length > 0 ? await LoadPaymentsAsync(request.Token) : [];
                request.Token.ThrowIfCancellationRequested();

                list.ItemsSource = items.OrderByDescending(item => item.ReservaId == recentBookingId)
                    .Select(item => BookingView(item, payments)).ToArray();
                ShowListStatus(items.Length, payments, "Todavía no tienes reservas. Elige un servicio para comenzar.");
            }
            else if (activeView == HomeView.Orders)
            {
                list.ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical);
                list.ItemTemplate = (DataTemplate)Application.Current!.Resources["RecordTemplate"];
                var items = await api.MyOrdersAsync(request.Token);
                var payments = items.Length > 0 ? await LoadPaymentsAsync(request.Token) : [];
                request.Token.ThrowIfCancellationRequested();

                list.ItemsSource = items.Select(item => OrderView(item, payments)).ToArray();
                ShowListStatus(items.Length, payments, "Todavía no tienes pedidos. Elige un producto para comenzar.");
            }
            else if (activeView == HomeView.Products)
            {
                var page = await api.SearchProductsAsync(productCatalog.Query, productCatalog.Page, request.Token, nearbyLocation,
                    nearbyLocation is null && productOrder == "cercania" ? null : productOrder, productBrand,
                    comparedProduct?.ArticuloId, nearbyLocation is null ? null : productRadius, productsInStock);
                request.Token.ThrowIfCancellationRequested();
                if (currentSession != api.SessionVersion) return;
                ShowCatalogPage(productCatalog, page.Items, page.Total, page.Pagina, ApiClient.ProductPageSize, "producto", ProductView);
            }
            else
            {
                var page = await api.SearchAsync(serviceCatalog.Query, serviceCatalog.Page, request.Token, nearbyLocation);
                request.Token.ThrowIfCancellationRequested();
                if (currentSession != api.SessionVersion) return;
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

    private void ShowCatalogPage<T>(CatalogState current, T[] items, int total, int page, int pageSize, string noun, Func<T, CatalogCardData> render)
    {
        current.Page = page;
        current.PageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
        UpdateHeader();

        list.ItemsLayout = new GridItemsLayout(2, ItemsLayoutOrientation.Vertical) { HorizontalItemSpacing = 8, VerticalItemSpacing = 4 };
        list.ItemTemplate = (DataTemplate)Resources["CatalogTemplate"];
        list.ItemsSource = items.Select(render).ToArray();
        var countLabel = total == 1 ? noun : noun + "s";
        Ui.Announce(status, total == 0 ? $"No encontramos {countLabel}. Prueba con otra búsqueda."
            : $"{total} {countLabel} · página {page} de {current.PageCount}");
    }

    private CatalogCardData ServiceView(ServiceItem item) => new("Servicio", "✦", item.Categoria,
        item.Nombre, ConDistancia(item.Negocio, item.DistanciaMetros), Ui.Price(item.Precio), $"{item.DuracionMinutos} min · { (item.AdmiteDomicilio ? "Puede atender a domicilio" : "Atención en sede") }",
        new CardAction("Ver horarios", async () => {
            if (navigating) return; navigating = true;
            try { preserveCatalogOnReturn = true; await Navigation.PushAsync(new ServicePage(api, item, ShowBookingAfterRequestAsync, OpenServiceSearchAsync)); }
            finally { navigating = false; }
        }, $"Ver horarios de {item.Nombre}")) { Photo = api.ApiImage("servicios", item.ServicioId) };

    private CatalogCardData ProductView(ProductItem item) => new("Producto", "◇", item.Categoria ?? "Producto",
        item.Nombre, item.Negocio ?? item.Descripcion ?? "Producto del catálogo", Ui.Price(item.Precio), ProductAvailability(item),
        new CardAction("Ver producto", () => ShowProductAsync(item), $"Ver producto {item.Nombre}"))
        {
            Photo = api.ApiImage("productos", item.ProductoId),
            Distance = item.DistanciaMetros is double meters ? Ui.Distance(meters) : null
        };

    private static string ConDistancia(string texto, double? distancia) => distancia is double metros ? $"{texto} · {Ui.Distance(metros)}" : texto;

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
            preserveCatalogOnReturn = true;
            await Navigation.PushAsync(new ProductDetailPage(api, item, cart, ShowOrdersAfterCheckoutAsync, OpenProductSearchAsync, CompareProductAsync));
        }
        finally { navigating = false; }
    }

    private async Task OpenProductSearchAsync()
    {
        while (Navigation.NavigationStack.LastOrDefault() != this)
            await Navigation.PopAsync(animated: false);
        section = MainSection.Home;
        SelectView(HomeView.Products);
        UpdateHeader();
        query.Focus();
    }

    private async Task OpenServiceSearchAsync()
    {
        while (Navigation.NavigationStack.LastOrDefault() != this)
            await Navigation.PopAsync(animated: false);
        section = MainSection.Home;
        SelectView(HomeView.Services);
        UpdateHeader();
        query.Focus();
    }

    private async Task<PaymentItem[]?> LoadPaymentsAsync(CancellationToken ct)
    {
        try { return await api.PaymentsAsync(ct); }
        catch (Exception) when (!ct.IsCancellationRequested && api.SignedIn) { return null; }
    }

    private void ShowListStatus(int count, PaymentItem[]? payments, string empty) =>
        Ui.Announce(status, count == 0 ? empty : payments is null ? "No se pudo consultar el pago. Pulsa Actualizar para intentarlo de nuevo." : null);

    private CardData BookingView(Booking item, PaymentItem[]? payments) => new(item.Servicio,
        $"{Ui.Day(item.InicioUtc)}, {Ui.Hour(item.InicioUtc)} (hora de Perú)\n{item.Profesional} · {item.Sede}",
        $"Reserva #{item.ReservaId} · {item.Estado}", $"Precio acordado {Ui.Price(item.PrecioAcordado)}\n{Ui.BookingProgress(item.Estado)}",
        [new CardAction("Detalle y gestión", () => new GestionApp(api,Navigation).BookingDetails(item.ReservaId)), ..PaymentActions(PaymentOrigin.From(item), payments)]);

    private CardData OrderView(OrderItem item, PaymentItem[]? payments) => new($"Pedido #{item.ReservaProductoId} · {item.Estado}",
        $"{Ui.Day(item.FechaReservaUtc)}, {Ui.Hour(item.FechaReservaUtc)} (hora de Perú)", Ui.Price(item.Total),
        $"{(item.ModalidadEntrega=="DOMICILIO" ? "Entrega a domicilio" : item.ModalidadEntrega=="RECOJO" ? "Recojo en local" : "Modalidad pendiente")} · {Ui.OrderProgress(item.Estado)}",
        [new CardAction("Detalle y gestión", () => new GestionApp(api,Navigation).OrderDetails(item.ReservaProductoId)), ..PaymentActions(PaymentOrigin.From(item), payments)]);

    private CardAction[] PaymentActions(PaymentOrigin origin, PaymentItem[]? payments)
    {
        if (payments is null) return [];
        var payment = origin.Find(payments);
        var caption = payment switch {
            null when origin.CanPay => "Pagar",
            { Estado: "PENDIENTE", Simulado: true } when origin.CanPay => "Continuar pago",
            { Estado: "RECHAZADO" } when origin.CanPay => "Nuevo intento",
            not null => "Ver pago",
            _ => null
        };
        return caption is null ? [] : [new CardAction(caption, () => OpenPaymentAsync(origin), $"{caption} · {origin.Title}")];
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
