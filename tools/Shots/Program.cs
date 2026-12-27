using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Inspyct.App;
using Inspyct.App.Pages;
using Inspyct.Core;
using Inspyct.Core.Rules;

namespace Shots;

/// <summary>
/// Saca una foto de cada pantalla en los dos idiomas y los dos temas, con datos inventados, y arma el ícono.
///   Shots pantallas CARPETA [real]
///   Shots readme CARPETA
///   Shots icono ARCHIVO.ico
///   Shots canal
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Inspyct.Core.Windows.CrashReports.Disable();
        // La copia que atiende pedidos tiene que ser el mismo programa que la abrió: acá, esta herramienta.
        if (args is [HelperServer.Argument, var pipe, var parent]) { Environment.ExitCode = HelperServer.Run(pipe, int.Parse(parent)); return; }
        if (args[0] == "canal") { Environment.ExitCode = Channel().GetAwaiter().GetResult(); return; }
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.InitializeComponent();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        if (args[0] == "icono") Icon(args[1]);
        else Screens(args[1], args.Contains("real"), args[0] == "readme");
    }

    // Las que van en el README, todas del mismo tamaño para que queden parejas.
    private static readonly Dictionary<string, string> Readme = new()
    {
        ["4-resultado"] = "resultado", ["5-Access"] = "entrar", ["6-antivirus"] = "antivirus", ["7-linea-de-tiempo"] = "linea-de-tiempo", ["8-cambios"] = "cambios",
    };

    private static void Screens(string folder, bool real, bool readme)
    {
        Directory.CreateDirectory(folder);
        var data = Directory.CreateTempSubdirectory("inspyct-shots").FullName;
        var report = real ? Wait(Checker.RunAsync(null)) : Sample.Report();
        try
        {
            foreach (var language in Texts.Languages)
                foreach (var theme in new[] { ThemeChoice.Light, ThemeChoice.Dark })
                {
                    var store = new Store(Path.Combine(data, language + theme));
                    store.Save(new Settings(language, theme, false));
                    Loc.Current.Language = language;
                    Theme.Apply(theme);
                    var state = new AppState(store);
                    var window = new MainWindow(state) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
                    window.Show();
                    void Save(string name, double height = 780)
                    {
                        if (readme) { if (!Readme.TryGetValue(name, out name!)) return; height = 780; }
                        window.Height = height;
                        Settle();
                        Write((FrameworkElement)window.Content, Path.Combine(folder, $"{name}-{language}-{theme}.png".ToLowerInvariant()));
                    }

                    Save("1-bienvenida");
                    store.Save(store.Settings with { WelcomeSeen = true });
                    window.ShowHome();
                    Save("2-inicio");
                    state.ShowProgress(true, 0);
                    Save("3-permiso");
                    state.ShowProgress(false, 19);
                    Save("3-revisando");
                    state.Show(report);
                    Save("4-resultado");
                    foreach (var area in Enum.GetValues<Area>()) { window.ShowArea(area); Save($"5-{area}", real ? 1500 : 1250); }
                    window.NavAntivirus.IsChecked = true;
                    window.Show(new AntivirusPage(window, state, Sample.Antivirus()));
                    Save("6-antivirus");
                    state.ShowScan(ScanKind.Quick, DateTime.Now.AddSeconds(-12));
                    Save("6-analizando");
                    state.ShowScan(null, default);
                    window.NavTimeline.IsChecked = true;
                    Save("7-linea-de-tiempo");
                    window.NavChanges.IsChecked = true;
                    Save("8-cambios-vacio");
                    foreach (var change in Sample.Changes()) store.Add(change);
                    window.Show(new ChangesPage(window, state));
                    Save("8-cambios");
                    window.ShowHome();
                    window.ShowArea(Area.Hidden);
                    var fix = Sample.Changes()[0].Request;
                    _ = window.AskAsync(Loc.Get("fix.title"), Loc.Get($"fix.{fix.Kind}", fix.Target, fix.Extra), Loc.Get("fix.confirm"), $"{Loc.Get("fix.undo.note")} {Loc.Get("fix.admin")}");
                    Save("9-confirmar");
                    window.Width = 880;
                    window.ShowHome();
                    window.CloseOverlayForShots();
                    Save("9-chica", 600);
                    window.Close();
                }
        }
        finally { Directory.Delete(data, true); }
    }

    /// <summary>Prueba el canal entre las dos copias sin pedir permiso de administrador.</summary>
    private static async Task<int> Channel()
    {
        await using var helper = await HelperClient.StartAsync(Environment.ProcessPath!, elevated: false);
        var gone = await helper!.SendAsync(new HelperRequest(HelperTask.Apply, new FixRequest(FixKind.Service, "no-existe-esto")));
        var denied = await helper.SendAsync(new HelperRequest(HelperTask.ReadAdminData));
        Console.WriteLine($"no existe: {gone}\nsin permiso: {denied}\nsigue abierto: {helper.IsConnected}");
        return gone.Gone && !denied.Ok && helper.IsConnected ? 0 : 1;
    }

    private static void Settle()
    {
        for (var i = 0; i < 3; i++) Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static T Wait<T>(Task<T> task)
    {
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => frame.Continue = false);
        Dispatcher.PushFrame(frame);
        return task.Result;
    }

    private static BitmapSource Draw(FrameworkElement element, double scale = 1)
    {
        var bitmap = new RenderTargetBitmap((int)(element.ActualWidth * scale), (int)(element.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        if (element is Panel { Background: null } panel) panel.SetResourceReference(Panel.BackgroundProperty, "Paper");
        element.UpdateLayout();
        bitmap.Render(element);
        return bitmap;
    }

    private static byte[] Png(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var memory = new MemoryStream();
        encoder.Save(memory);
        return memory.ToArray();
    }

    private static void Write(FrameworkElement element, string path) => File.WriteAllBytes(path, Png(Draw(element)));

    private static void Icon(string path)
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
        var images = sizes.Select(size => Png(Logo(size))).ToList();
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
            var offset = 6 + 16 * sizes.Length;
            for (var i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)(sizes[i] % 256)); writer.Write((byte)(sizes[i] % 256));
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)32);
                writer.Write(images[i].Length); writer.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) writer.Write(image);
        }
        File.WriteAllBytes(Path.ChangeExtension(path, "png"), images[^1]);
    }

    private static BitmapSource Logo(int size)
    {
        // El ojo espía de costado. En tamaños chicos ocupa todo el ancho para que se entienda.
        var small = size <= 32;
        var eye = new Eye
        {
            Width = size * (small ? .94 : .8), Height = size * (small ? .56 : .48), Gaze = .75,
            Outline = Brush("#161B33"), White = Brushes.White, Iris = Brush("#2B3A9F"), Track = Brush("#2B3A9F"), Pupil = Brush("#161B33"),
        };
        var box = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .2), Background = Brush("#F4EE7A"), Child = eye };
        box.Measure(new Size(size, size));
        box.Arrange(new Rect(0, 0, size, size));
        return Draw(box);
        static SolidColorBrush Brush(string color) => (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    }
}
