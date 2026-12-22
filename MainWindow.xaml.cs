using AsistenteWindows.Pages;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AsistenteWindows;

/// <summary>Un módulo del menú principal.</summary>
public sealed record Module(string Title, string Description, string Glyph, Func<UIElement> Create, string Group = "");

public sealed partial class MainWindow : Window
{
    // Cada pantalla se crea la primera vez y se conserva: así no se pierde lo que está en curso.
    private readonly Dictionary<string, UIElement> _pages = [];
    private readonly List<Module> _modules;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        AppWindow.TitleBar.PreferredTheme = TitleBarTheme.Dark;

        _modules =
        [
            new("Actualizaciones", "Ver y actualizar programas", "\uE895", () => new UpdatesPage(), "Programas"),
            new("Instalar y desinstalar", "Buscar y quitar programas", "\uE71D", () => new AppsPage(), "Programas"),
            new("Apps preinstaladas", "Quitar lo que trae Windows", "\uECAA", () => new PreinstalledPage(), "Programas"),
            new("Kit para PC nuevo", "Perfiles de instalación", "\uE7B8", () => new KitPage(), "Programas"),
            new("Programas de inicio", "Qué arranca con Windows", "\uE7E8", () => new StartupPage(), "Programas"),

            new("Unir a un dominio", "Preparar equipos en serie", "\uE968", () => new DomainPage(), "Despliegue"),
            new("Iconos para usuarios", "Accesos directos al escritorio", "\uE8A7", () => new IconsPage(), "Despliegue"),
            new("Configurar Java", "Actualizaciones y sitios permitidos", "\uE943", () => new JavaPage(), "Despliegue"),
            new("Edge en modo IE", "Sitios que necesitan IE", "\uE774", () => new EdgePage(), "Despliegue"),

            new("Información del equipo", "Datos para soporte, con informe", "\uE7F8", () => new SystemInfoPage(), "Diagnóstico"),
            new("Informe para soporte", "Todo el equipo en un texto, para IA", "\uE9D9", () => new ReportPage(), "Diagnóstico"),
            new("Salud del equipo", "Discos, batería y errores", "\uE95E", () => new HealthPage(), "Diagnóstico"),
            new("Fallos y pantallazos azules", "Apagados inesperados y BSOD", "\uE783", () => new CrashPage(), "Diagnóstico"),
            new("Controladores", "Drivers con problemas y respaldo", "\uE964", () => new DriversPage(), "Diagnóstico"),

            new("Archivos grandes y duplicados", "Qué ocupa más espacio", "\uE838", () => new BigFilesPage(), "Mantenimiento"),
            new("Privacidad y ajustes", "Punto de restauración y ajustes", "\uE713", () => new TweaksPage(), "Mantenimiento"),
            new("Limpieza de disco", "Temporales, papelera y cachés", "\uE74D", () => new CleanupPage(), "Mantenimiento"),
            new("Reparación de Windows", "SFC, DISM, impresión y más", "\uE90F", () => new RepairPage(), "Mantenimiento"),
            new("Windows Update", "Pendientes, historial y reparación", "\uE777", () => new WinUpdatePage(), "Mantenimiento"),
            new("Impresoras", "Cola, trabajos atascados y prueba", "\uE749", () => new PrintersPage(), "Mantenimiento"),
            new("Procesos y puertos", "Qué gasta memoria y qué escucha", "\uE9D9", () => new ProcessesPage(), "Mantenimiento"),
            new("Respaldo rápido", "Copia tus archivos a otro disco", "\uE8F1", () => new BackupPage(), "Mantenimiento"),
            new("Tareas programadas", "Mantenimiento automático", "\uE787", () => new SchedulePage(), "Mantenimiento"),

            new("Diagnóstico de red", "Conexión, DNS, Wi-Fi y QR", "\uE968", () => new NetworkPage(), "Red y seguridad"),
            new("Hosts y DNS", "Cambia el DNS y edita hosts", "\uE774", () => new HostsDnsPage(), "Red y seguridad"),
            new("Seguridad", "Defender, firewall, BitLocker", "\uE72E", () => new SecurityPage(), "Red y seguridad"),
            new("Equipos remotos", "Consulta y reinicia otros PC", "\uE8AF", () => new RemotePage(), "Red y seguridad"),

            new("Accesos rápidos", "Herramientas de Windows", "\uE71B", () => new ShortcutsPage(), "Herramientas"),
        ];

        // Módulos propios de cada marca: solo aparecen en sus equipos.
        if (Services.Vendor.IsAsus)
        {
            _modules.Add(new("Equipo ASUS", "Herramientas, servicios y BIOS", "\uE7F4", () => new AsusPage(), "Herramientas"));
        }

        Nav.MenuItems.Add(Item("Inicio", "\uE80F"));
        foreach (var group in _modules.GroupBy(m => m.Group))
        {
            Nav.MenuItems.Add(new NavigationViewItemHeader { Content = group.Key });
            foreach (var module in group)
            {
                Nav.MenuItems.Add(Item(module.Title, module.Glyph));
            }
        }

        Nav.FooterMenuItems.Add(Item("Registro de actividad", "\uE81C"));
        _aboutItem = Item("Acerca de la app", "\uE946");
        Nav.FooterMenuItems.Add(_aboutItem);

        Services.Settings.ThemeChanged += ApplyTheme;
        ApplyTheme();

        // Si Windows cambia de modo claro a oscuro con la app abierta, la app lo sigue.
        _systemColors.ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (Services.Settings.FollowsSystem)
            {
                ApplyTheme();
            }
        });

        var openUpdates = Environment.GetCommandLineArgs().Contains(App.UpdatesArgument);
        Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>()
            .First(i => (string)i.Tag == (openUpdates ? "Actualizaciones" : "Inicio"));

        // Los cuadros de aviso necesitan la ventana ya dibujada, y solo puede haber uno a la vez.
        RoutedEventHandler? ready = null;
        ready = async (_, _) =>
        {
            Nav.Loaded -= ready;
            await OfferPendingKitAsync();
            // Avisa en el menú cuando haya una versión nueva.
            await CheckAppUpdateAsync();
        };
        Nav.Loaded += ready;
    }

    /// <summary>Tras unir un equipo al dominio y reiniciar, ofrece seguir con su kit de programas.</summary>
    private async Task OfferPendingKitAsync()
    {
        try
        {
            if (Services.DomainJoin.TakePending() is { } pending
                && await Ui.Kit.ConfirmAsync(Nav, "Continuar la preparación",
                    $"Este equipo se llama {pending.Name}. ¿Instalar ahora el kit «{pending.Kit}»?",
                    "Ver el kit", "Ahora no", acceptIsDefault: true))
            {
                KitPage.Requested = pending.Kit;
                Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == "Kit para PC nuevo");
            }
        }
        catch (Exception ex)
        {
            Services.ActivityLog.Write("No se pudo ofrecer el kit pendiente: " + ex.Message);
        }
    }

    private readonly NavigationViewItem _aboutItem;
    private readonly Windows.UI.ViewManagement.UISettings _systemColors = new();

    private async Task CheckAppUpdateAsync()
    {
        try
        {
            if (await Services.SelfUpdater.CheckAsync(Services.Settings.Repository) is { } release)
            {
                _aboutItem.InfoBadge = new InfoBadge();
                _aboutItem.Content = "Acerca de la app (nueva versión)";
                await AnnounceAsync(release);
            }
        }
        catch (Exception ex)
        {
            Services.ActivityLog.Write("No se pudo buscar actualización de la app: " + ex.Message);
        }
    }

    /// <summary>Aviso emergente, una sola vez por versión: «Más tarde» no vuelve a molestar con esa versión.</summary>
    private async Task AnnounceAsync(Services.AppRelease release)
    {
        var marker = Path.Combine(Services.ActivityLog.Folder, "aviso-version.txt");
        try
        {
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == release.Tag)
            {
                return;
            }

            Directory.CreateDirectory(Services.ActivityLog.Folder);
            File.WriteAllText(marker, release.Tag);
        }
        catch (IOException)
        {
            // Si no se puede recordar, el aviso puede repetirse: es lo menos malo.
        }

        if (await Ui.Kit.ConfirmAsync(Nav, "Hay una versión nueva",
                $"Está disponible {release.Tag} de JSCDev Asistente (tienes la {Services.SelfUpdater.CurrentText}). Puedes ver sus novedades e instalarla desde «Acerca de la app».",
                "Ver novedades", "Más tarde", acceptIsDefault: true))
        {
            Nav.SelectedItem = _aboutItem;
        }
    }

    // Claro y oscuro cambian los colores compartidos; el menú lateral conserva siempre los de la marca.
    private static readonly (string Key, string Dark, string Light)[] Palette =
    [
        ("NightBrush", "252525", "F2F4F5"),
        ("NavigationViewContentBackground", "252525", "F2F4F5"),
        ("CardBrush", "2F2F2F", "FFFFFF"),
        ("LineBrush", "3D3D3D", "D3D9DD"),
        ("MutedBrush", "A9B0B5", "5A656B"),
    ];

    private void ApplyTheme()
    {
        var light = Services.Settings.IsLight;
        foreach (var (key, dark, lightColor) in Palette)
        {
            var hex = light ? lightColor : dark;
            ((SolidColorBrush)Application.Current.Resources[key]).Color = Windows.UI.Color.FromArgb(
                255, Convert.ToByte(hex[..2], 16), Convert.ToByte(hex[2..4], 16), Convert.ToByte(hex[4..], 16));
        }

        foreach (var page in _pages.Values.OfType<FrameworkElement>())
        {
            page.RequestedTheme = light ? ElementTheme.Light : ElementTheme.Dark;
        }
    }

    private void PaneButton_Click(object sender, RoutedEventArgs e)
    {
        var open = !Nav.IsPaneOpen;
        Nav.IsPaneOpen = open;

        // Abierto: flecha a la izquierda, al borde derecho. Contraído: flecha a la derecha, centrada.
        PaneArrow.Glyph = open ? "\uE76B" : "\uE76C";
        PaneButton.HorizontalAlignment = open ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        ToolTipService.SetToolTip(PaneButton, open ? "Contraer el menú" : "Expandir el menú");
    }

    private static NavigationViewItem Item(string title, string glyph)
    {
        var item = new NavigationViewItem
        {
            Content = Services.WhatsNew.IsNew(title) ? NewLabel(title) : title,
            Tag = title,
            Icon = new FontIcon { Glyph = glyph },
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, title);
        return item;
    }

    /// <summary>El nombre con una etiqueta «Nuevo» al lado.</summary>
    private static StackPanel NewLabel(string title)
    {
        var pill = new Border
        {
            Background = Ui.Kit.Brush("BrandBrush"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 1, 7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = "Nuevo",
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black),
            },
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(pill, "Nuevo");
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = title }, pill },
        };
    }

    private void Open(Module module)
        => Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == module.Title);

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string title })
        {
            return;
        }

        // Al abrir una herramienta nueva por primera vez, se le quita la etiqueta.
        if (Services.WhatsNew.IsNew(title))
        {
            Services.WhatsNew.MarkSeen(title);
            ((NavigationViewItem)args.SelectedItem).Content = title;
        }

        if (!_pages.TryGetValue(title, out var page))
        {
            page = title switch
            {
                "Inicio" => new HomePage(_modules, Open),
                "Registro de actividad" => new LogPage(),
                "Acerca de la app" => new AboutPage(),
                _ => _modules.First(m => m.Title == title).Create(),
            };
            _pages[title] = page;
            if (page is FrameworkElement element)
            {
                element.RequestedTheme = Services.Settings.IsLight ? ElementTheme.Light : ElementTheme.Dark;
            }
        }

        Nav.Content = page;
    }
}
