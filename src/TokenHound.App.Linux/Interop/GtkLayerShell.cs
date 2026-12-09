using System.Runtime.InteropServices;

namespace TokenHound.App.Linux.Interop;

/// <summary>
/// Layer ordering levels exposed by <c>gtk4-layer-shell</c>.
/// </summary>
internal enum LayerShellLayer
{
    Background = 0,
    Bottom = 1,
    Top = 2,
    Overlay = 3
}

/// <summary>
/// Screen edges to anchor or apply margins to in <c>gtk4-layer-shell</c>.
/// </summary>
internal enum LayerShellEdge
{
    Left = 0,
    Right = 1,
    Top = 2,
    Bottom = 3
}

/// <summary>
/// Keyboard focus modes supported by <c>gtk4-layer-shell</c>.
/// </summary>
internal enum LayerShellKeyboardMode
{
    None = 0,
    Exclusive = 1,
    OnDemand = 2
}

/// <summary>
/// P/Invoke bindings over <c>libgtk4-layer-shell.so.0</c> for GTK4 layer surfaces.
/// </summary>
internal static class GtkLayerShell
{
    private const string LIBRARY_NAME = "libgtk4-layer-shell.so.0";

    public static bool IsSupported()
        => gtk_layer_is_supported();

    public static void InitForWindow(Gtk.Window window)
        => gtk_layer_init_for_window(GetHandle(window));

    public static void SetNamespace(Gtk.Window window, string nameSpace)
        => gtk_layer_set_namespace(GetHandle(window), nameSpace);

    public static void SetLayer(Gtk.Window window, LayerShellLayer layer)
        => gtk_layer_set_layer(GetHandle(window), (int)layer);

    public static void SetAnchor(
        Gtk.Window window,
        LayerShellEdge edge,
        bool anchorToEdge)
        => gtk_layer_set_anchor(
            GetHandle(window),
            (int)edge,
            anchorToEdge
        );

    public static void SetMargin(
        Gtk.Window window,
        LayerShellEdge edge,
        int marginSize)
        => gtk_layer_set_margin(
            GetHandle(window),
            (int)edge,
            marginSize
        );

    public static void SetExclusiveZone(Gtk.Window window, int exclusiveZone)
        => gtk_layer_set_exclusive_zone(GetHandle(window), exclusiveZone);

    public static void SetKeyboardMode(Gtk.Window window, LayerShellKeyboardMode mode)
        => gtk_layer_set_keyboard_mode(GetHandle(window), (int)mode);

    public static void SetMonitor(Gtk.Window window, Gdk.Monitor? monitor)
        => gtk_layer_set_monitor(
            GetHandle(window),
            monitor?.Handle.DangerousGetHandle() ?? IntPtr.Zero
        );

    private static IntPtr GetHandle(Gtk.Window window)
    {

        ArgumentNullException.ThrowIfNull(window);

        return window.Handle.DangerousGetHandle();
    }

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool gtk_layer_is_supported();

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_init_for_window(IntPtr window);

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_namespace(
        IntPtr window,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string nameSpace
    );

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_layer(IntPtr window, int layer);

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_anchor(
        IntPtr window,
        int edge,
        [MarshalAs(UnmanagedType.Bool)] bool anchorToEdge
    );

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_margin(
        IntPtr window,
        int edge,
        int marginSize
    );

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_exclusive_zone(IntPtr window, int exclusiveZone);

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_keyboard_mode(IntPtr window, int mode);

    [DllImport(LIBRARY_NAME, ExactSpelling = true)]
    private static extern void gtk_layer_set_monitor(IntPtr window, IntPtr monitor);
}
