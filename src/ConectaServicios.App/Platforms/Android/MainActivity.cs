using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;

namespace ConectaServicios.Cliente;

[Activity(Theme = "@style/Maui.MainTheme", MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation |
        ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity
{
    protected override void OnPostCreate(Bundle? savedInstanceState)
    {
        base.OnPostCreate(savedInstanceState);
        if (FindViewById(Android.Resource.Id.Content) is not { } content) return;
        // La raíz de la actividad recibe los insets antes de que MAUI mida las páginas.
        ViewCompat.SetOnApplyWindowInsetsListener(content, new SafeAreaListener());
        ViewCompat.RequestApplyInsets(content);
    }

    private sealed class SafeAreaListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(Android.Views.View? view, WindowInsetsCompat? insets)
        {
            int regions = WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout() | WindowInsetsCompat.Type.Ime();
            if (view is null || insets?.GetInsets(regions) is not { } edges) return insets;
            view.SetPadding(edges.Left, edges.Top, edges.Right, edges.Bottom);
            // Las páginas ya están dentro de esos márgenes.
            return new WindowInsetsCompat.Builder(insets).SetInsets(regions, AndroidX.Core.Graphics.Insets.Of(0, 0, 0, 0))?.Build();
        }
    }
}
