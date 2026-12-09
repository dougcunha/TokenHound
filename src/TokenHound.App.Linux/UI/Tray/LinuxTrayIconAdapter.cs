using Serilog;
using Tmds.DBus;
using TokenHound.App.UI.Tray;

namespace TokenHound.App.Linux.UI.Tray;

/// <summary>
/// Implements <see cref="ITrayIcon"/> over Session D-Bus (<c>org.kde.StatusNotifierItem</c> and <c>com.canonical.dbusmenu</c>).
/// </summary>
internal sealed class LinuxTrayIconAdapter : ITrayIcon
{
    private const string WATCHER_SERVICE = "org.kde.StatusNotifierWatcher";
    private const string NOTIFICATIONS_SERVICE = "org.freedesktop.Notifications";
    private const string ICON_NAME = "tokenhound";
    private static readonly ObjectPath WATCHER_PATH = new("/StatusNotifierWatcher");
    private static readonly ObjectPath NOTIFICATIONS_PATH = new("/org/freedesktop/Notifications");

    private readonly Action<Action> _dispatch;
    private readonly DbusMenuObject _menuObject = new();
    private StatusNotifierItemObject? _itemObject;
    private Connection? _connection;
    private IDisposable? _notificationWatcher;
    private uint _lastNotificationId;
    private bool _disposed;

    public LinuxTrayIconAdapter(Action<Action> dispatch)
    {

        ArgumentNullException.ThrowIfNull(dispatch);

        _dispatch = dispatch;
    }

    /// <inheritdoc />
    public event EventHandler? NotificationClicked;

    /// <inheritdoc />
    public event EventHandler? LeftClicked;

    /// <inheritdoc />
    public event EventHandler? DoubleClicked;

    /// <inheritdoc />
    public event EventHandler? MenuOpening;

    /// <inheritdoc />
    public event EventHandler<TrayMenuItemKey>? MenuItemInvoked;

    /// <inheritdoc />
    public void Show(
        Uri iconSource,
        string tooltip,
        TrayMenuDescriptor menu)
    {

        ArgumentNullException.ThrowIfNull(iconSource);
        ArgumentNullException.ThrowIfNull(menu);

        var iconThemePath = ResolveIconThemePath(iconSource);
        _itemObject = new StatusNotifierItemObject(ICON_NAME, iconThemePath, tooltip);
        _itemObject.Activated += OnItemActivated;
        _itemObject.SecondaryActivated += OnItemSecondaryActivated;

        _menuObject.Initialize(menu);
        _menuObject.MenuOpening += OnMenuOpening;
        _menuObject.MenuItemInvoked += OnMenuItemInvoked;

        _ = ConnectAndRegisterAsync();
    }

    /// <inheritdoc />
    public void UpdateToggleHeader(string header)
        => _menuObject.UpdateToggleHeader(header);

    /// <inheritdoc />
    public void ShowNotification(string title, string message)
        => _ = SendNotificationAsync(title, message);

    /// <inheritdoc />
    public void Dispose()
    {

        if (_disposed)
            return;

        _disposed = true;

        if (_itemObject is not null)
        {

            _itemObject.Activated -= OnItemActivated;
            _itemObject.SecondaryActivated -= OnItemSecondaryActivated;
        }

        _menuObject.MenuOpening -= OnMenuOpening;
        _menuObject.MenuItemInvoked -= OnMenuItemInvoked;

        _notificationWatcher?.Dispose();
        _notificationWatcher = null;
        _connection?.Dispose();
        _connection = null;
    }

    private async Task ConnectAndRegisterAsync()
    {

        try
        {

            var address = Address.Session;

            if (string.IsNullOrWhiteSpace(address) || _itemObject is null || _disposed)
                return;

            var connection = new Connection(address);
            await connection.ConnectAsync().ConfigureAwait(false);

            if (_disposed)
            {

                connection.Dispose();

                return;
            }

            _connection = connection;
            var serviceName = $"org.kde.StatusNotifierItem-{Environment.ProcessId}-1";

            await connection.RegisterObjectAsync(_menuObject).ConfigureAwait(false);
            await connection.RegisterObjectAsync(_itemObject).ConfigureAwait(false);
            await connection.RegisterServiceAsync(serviceName).ConfigureAwait(false);

            var watcher = connection.CreateProxy<IStatusNotifierWatcher>(WATCHER_SERVICE, WATCHER_PATH);
            await watcher.RegisterStatusNotifierItemAsync(serviceName).ConfigureAwait(false);
            await SubscribeNotificationActionsAsync(connection).ConfigureAwait(false);

            Log.Information("Linux StatusNotifierItem tray icon registered as {ServiceName}", serviceName);
        }
        catch (Exception ex)
        {

            Log.Warning(ex, "Linux StatusNotifierItem tray registration unavailable; continuing without tray icon");
        }
    }

    private async Task SubscribeNotificationActionsAsync(Connection connection)
    {

        try
        {

            var notifications = connection.CreateProxy<IFreedesktopNotifications>(NOTIFICATIONS_SERVICE, NOTIFICATIONS_PATH);
            _notificationWatcher = await notifications.WatchActionInvokedAsync(OnNotificationActionInvoked).ConfigureAwait(false);
        }
        catch (Exception ex)
        {

            Log.Debug(ex, "Freedesktop notification action watcher unavailable");
        }
    }

    private async Task SendNotificationAsync(string title, string message)
    {

        if (_connection is null || _disposed)
            return;

        try
        {

            var notifications = _connection.CreateProxy<IFreedesktopNotifications>(
                NOTIFICATIONS_SERVICE,
                NOTIFICATIONS_PATH
            );

            _lastNotificationId = await notifications.NotifyAsync(
                "TokenHound",
                0,
                ICON_NAME,
                title,
                message,
                ["default", "Review"],
                new Dictionary<string, object>(),
                5000
            ).ConfigureAwait(false);
        }
        catch (Exception ex)
        {

            Log.Debug(ex, "Freedesktop notification delivery failed");
        }
    }

    private void OnNotificationActionInvoked((uint id, string actionKey) args)
    {

        if (args.id == 0 || args.id != _lastNotificationId)
            return;

        _dispatch(() => NotificationClicked?.Invoke(this, EventArgs.Empty));
    }

    private static string ResolveIconThemePath(Uri iconSource)
    {

        if (iconSource.IsFile)
        {

            var directory = Path.GetDirectoryName(iconSource.LocalPath);

            if (!string.IsNullOrWhiteSpace(directory))
                return directory;
        }

        return Path.Combine(AppContext.BaseDirectory, "Assets");
    }

    private void OnItemActivated(object? sender, EventArgs e)
        => _dispatch(() => LeftClicked?.Invoke(this, EventArgs.Empty));

    private void OnItemSecondaryActivated(object? sender, EventArgs e)
        => _dispatch(() => DoubleClicked?.Invoke(this, EventArgs.Empty));

    private void OnMenuOpening(object? sender, EventArgs e)
        => _dispatch(() => MenuOpening?.Invoke(this, EventArgs.Empty));

    private void OnMenuItemInvoked(object? sender, TrayMenuItemKey key)
        => _dispatch(() => MenuItemInvoked?.Invoke(this, key));
}
