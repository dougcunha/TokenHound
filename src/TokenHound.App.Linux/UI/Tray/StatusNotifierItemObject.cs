using Tmds.DBus;

namespace TokenHound.App.Linux.UI.Tray;

/// <summary>
/// Implements <c>org.kde.StatusNotifierItem</c> for the Linux system tray area.
/// </summary>
internal sealed class StatusNotifierItemObject : IStatusNotifierItem
{
    public static readonly ObjectPath PATH = new("/StatusNotifierItem");

    private readonly StatusNotifierItemProperties _properties;

    private event Action? NewTitle;

    private event Action? NewIcon;

    private event Action? NewAttentionIcon;

    private event Action<string>? NewStatus;

    private event Action<PropertyChanges>? PropertiesChanged;

    public StatusNotifierItemObject(
        string iconName,
        string iconThemePath,
        string tooltip)
    {

        _properties = new StatusNotifierItemProperties
        {
            IconName = iconName,
            IconThemePath = iconThemePath,
            Title = tooltip,
            ToolTip = (iconName, [], tooltip, string.Empty)
        };
    }

    public event EventHandler? Activated;

    public event EventHandler? SecondaryActivated;

    public ObjectPath ObjectPath
        => PATH;

    public Task ActivateAsync(int x, int y)
    {

        Activated?.Invoke(this, EventArgs.Empty);

        return Task.CompletedTask;
    }

    public Task SecondaryActivateAsync(int x, int y)
    {

        SecondaryActivated?.Invoke(this, EventArgs.Empty);

        return Task.CompletedTask;
    }

    public Task ContextMenuAsync(int x, int y)
        => Task.CompletedTask;

    public Task ScrollAsync(int delta, string orientation)
        => Task.CompletedTask;

    public Task<IDisposable> WatchNewTitleAsync(Action handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(NewTitle),
            handler
        );

    public Task<IDisposable> WatchNewIconAsync(Action handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(NewIcon),
            handler
        );

    public Task<IDisposable> WatchNewAttentionIconAsync(Action handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(NewAttentionIcon),
            handler
        );

    public Task<IDisposable> WatchNewStatusAsync(Action<string> handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(NewStatus),
            handler
        );

    public Task<object> GetAsync(string prop)
        => Task.FromResult<object>(prop switch
        {
            nameof(StatusNotifierItemProperties.Category) => _properties.Category,
            nameof(StatusNotifierItemProperties.Id) => _properties.Id,
            nameof(StatusNotifierItemProperties.Title) => _properties.Title,
            nameof(StatusNotifierItemProperties.Status) => _properties.Status,
            nameof(StatusNotifierItemProperties.WindowId) => _properties.WindowId,
            nameof(StatusNotifierItemProperties.IconName) => _properties.IconName,
            nameof(StatusNotifierItemProperties.IconThemePath) => _properties.IconThemePath,
            nameof(StatusNotifierItemProperties.ItemIsMenu) => _properties.ItemIsMenu,
            nameof(StatusNotifierItemProperties.Menu) => _properties.Menu,
            nameof(StatusNotifierItemProperties.ToolTip) => _properties.ToolTip,
            _ => string.Empty
        });

    public Task<StatusNotifierItemProperties> GetAllAsync()
        => Task.FromResult(_properties);

    public Task SetAsync(string prop, object val)
        => Task.CompletedTask;

    public Task<IDisposable> WatchPropertiesAsync(Action<PropertyChanges> handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(PropertiesChanged),
            handler
        );
}
