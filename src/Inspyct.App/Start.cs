using System.Windows.Interop;
using System.Windows.Media;
using Inspyct.Core;
using Inspyct.Core.Windows;

namespace Inspyct.App;

public static class Start
{
    [STAThread]
    public static int Main(string[] args)
    {
        CrashReports.Disable();
        // Segunda copia, con permiso de administrador: no abre ninguna ventana.
        if (args is [HelperServer.Argument, var pipe, var parent] && int.TryParse(parent, out var id)) return HelperServer.Run(pipe, id);
        // La ventana la dibuja el procesador: es casi todo texto, y usar la placa de video suma más de 100 MB de memoria.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var app = new App();
        app.InitializeComponent();
        app.Startup += (_, _) => app.Open();
        return app.Run();
    }
}
