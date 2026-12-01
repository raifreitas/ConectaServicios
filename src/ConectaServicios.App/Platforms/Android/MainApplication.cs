using Android.App;
using Android.Runtime;

namespace ConectaServicios.Cliente;

#if DEBUG || CONECTASERVICIOS_DEMO_HOTSPOT
[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
[Application]
#endif
public sealed class MainApplication : MauiApplication
{
    public MainApplication(nint handle, JniHandleOwnership ownership) : base(handle, ownership)
    {
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
