using TokenHound.App.Presentation;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Modeless dark GTK4 dialog displaying TokenHound logo, version badge, and summary.
/// </summary>
internal sealed class AboutDialog
{
    private readonly Gtk.Application _application;
    private Gtk.Window? _window;

    public AboutDialog(Gtk.Application application)
        => _application = application;

    public void Show()
    {

        if (_window is not null)
        {

            _window.Present();

            return;
        }

        var info = ApplicationInfo.Current;

        _window = Gtk.Window.New();
        _window.SetApplication(_application);
        _window.Title = $"About {info.Name}";
        _window.SetDefaultSize(420, 220);
        _window.Resizable = false;
        _window.AddCssClass("th-dialog");

        var root = Gtk.Box.New(Gtk.Orientation.Vertical, 14);
        root.SetMarginTop(20);
        root.SetMarginBottom(20);
        root.SetMarginStart(24);
        root.SetMarginEnd(24);

        root.Append(BuildHeader(info));

        var description = Gtk.Label.New(info.Description);
        description.AddCssClass("th-muted");
        description.SetWrap(true);
        description.SetXalign(0);
        root.Append(description);

        var close = Gtk.Button.NewWithLabel("Close");
        close.AddCssClass("th-button");
        close.SetHalign(Gtk.Align.End);
        close.OnClicked += (_, _) => _window?.Close();
        root.Append(close);

        _window.SetChild(root);
        _window.OnCloseRequest += (_, _) =>
        {
            _window = null;

            return false;
        };
        _window.Present();
    }

    public void Close()
        => _window?.Close();

    private static Gtk.Box BuildHeader(ApplicationInfo info)
    {

        var header = Gtk.Box.New(Gtk.Orientation.Horizontal, 12);
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "tokenhound.png");

        if (File.Exists(logoPath))
        {

            var image = Gtk.Image.NewFromFile(logoPath);
            image.SetPixelSize(44);
            header.Append(image);
        }

        var titleCol = Gtk.Box.New(Gtk.Orientation.Vertical, 4);
        var title = Gtk.Label.New(info.Name);
        title.AddCssClass("th-dialog-title");
        title.SetXalign(0);

        var version = Gtk.Label.New($"v{info.DisplayVersion}");
        version.AddCssClass("th-badge");
        version.AddCssClass("badge-ok");
        version.SetHalign(Gtk.Align.Start);

        titleCol.Append(title);
        titleCol.Append(version);
        header.Append(titleCol);

        return header;
    }
}
