namespace ConectaServicios.Cliente;

internal sealed class RecordRow<T>(Func<T, View> render) : ContentView
{
    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        Content = BindingContext is T item ? render(item) : null;
        Padding = new Thickness(0, 0, 4, 9);
    }
}
