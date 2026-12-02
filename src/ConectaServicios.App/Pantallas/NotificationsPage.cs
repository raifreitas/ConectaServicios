namespace ConectaServicios.Cliente;

internal sealed class NotificationsPage : ContentPage
{
    private readonly ApiClient api;
    private readonly VerticalStackLayout items = new() { Spacing = 12, Padding = new Thickness(20) };

    internal NotificationsPage(ApiClient api)
    {
        this.api = api;
        Title = "Notificaciones";
        Content = new ScrollView { Content = items };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        items.Clear();
        try
        {
            var notices = await api.NotificationsAsync();
            if (notices.Length == 0) items.Add(new Label { Text = "Aún no hay notificaciones." });
            foreach (var notice in notices)
                items.Add(new Border
                {
                    Padding = new Thickness(14),
                    Content = new VerticalStackLayout
                    {
                        Spacing = 5,
                        Children =
                        {
                            new Label { Text = notice.Titulo, FontAttributes = FontAttributes.Bold },
                            new Label { Text = notice.Mensaje },
                            new Label { Text = notice.FechaUtc.ToLocalTime().ToString("g"), FontSize = 12 }
                        }
                    }
                });
        }
        catch (Exception ex) { items.Add(new Label { Text = ex.Message }); }
    }
}
