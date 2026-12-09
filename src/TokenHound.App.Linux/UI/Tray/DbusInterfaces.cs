using Tmds.DBus;

namespace TokenHound.App.Linux.UI.Tray;

[DBusInterface("org.kde.StatusNotifierWatcher")]
internal interface IStatusNotifierWatcher : IDBusObject
{
    Task RegisterStatusNotifierItemAsync(string service);
}

[DBusInterface("org.kde.StatusNotifierItem")]
internal interface IStatusNotifierItem : IDBusObject
{
    Task ActivateAsync(int x, int y);

    Task SecondaryActivateAsync(int x, int y);

    Task ContextMenuAsync(int x, int y);

    Task ScrollAsync(int delta, string orientation);

    Task<IDisposable> WatchNewTitleAsync(Action handler);

    Task<IDisposable> WatchNewIconAsync(Action handler);

    Task<IDisposable> WatchNewAttentionIconAsync(Action handler);

    Task<IDisposable> WatchNewStatusAsync(Action<string> handler);

    Task<object> GetAsync(string prop);

    Task<StatusNotifierItemProperties> GetAllAsync();

    Task SetAsync(string prop, object val);

    Task<IDisposable> WatchPropertiesAsync(Action<PropertyChanges> handler);
}

[Dictionary]
internal sealed class StatusNotifierItemProperties
{
    public string Category { get; set; } = "ApplicationStatus";

    public string Id { get; set; } = "tokenhound";

    public string Title { get; set; } = "TokenHound";

    public string Status { get; set; } = "Active";

    public uint WindowId { get; set; }

    public string IconName { get; set; } = "tokenhound";

    public string IconThemePath { get; set; } = string.Empty;

    public bool ItemIsMenu { get; set; }

    public ObjectPath Menu { get; set; } = new("/StatusNotifierMenu");

    public (string, (int, int, byte[])[], string, string) ToolTip { get; set; } =
        ("tokenhound", [], "TokenHound", string.Empty);
}

[DBusInterface("com.canonical.dbusmenu")]
internal interface IDBusMenu : IDBusObject
{
    Task<(uint revision, (int, IDictionary<string, object>, object[]) layout)> GetLayoutAsync(
        int parentId,
        int recursionDepth,
        string[] propertyNames
    );

    Task<(int, IDictionary<string, object>)[]> GetGroupPropertiesAsync(
        int[] ids,
        string[] propertyNames
    );

    Task<object> GetPropertyAsync(int id, string name);

    Task EventAsync(
        int id,
        string eventId,
        object data,
        uint timestamp
    );

    Task<int[]> EventGroupAsync((int, string, object, uint)[] events);

    Task<bool> AboutToShowAsync(int id);

    Task<(int[] updatesNeeded, int[] idErrors)> AboutToShowGroupAsync(int[] ids);

    Task<IDisposable> WatchLayoutUpdatedAsync(Action<(uint revision, int parent)> handler);

    Task<IDisposable> WatchItemsPropertiesUpdatedAsync(
        Action<((int, IDictionary<string, object>)[] updatedProps, (int, string[])[] removedProps)> handler
    );

    Task<object> GetAsync(string prop);

    Task<DBusMenuProperties> GetAllAsync();

    Task SetAsync(string prop, object val);

    Task<IDisposable> WatchPropertiesAsync(Action<PropertyChanges> handler);
}

[Dictionary]
internal sealed class DBusMenuProperties
{
    public uint Version { get; set; } = 3;

    public string TextDirection { get; set; } = "ltr";

    public string Status { get; set; } = "normal";

    public string[] IconThemePath { get; set; } = [];
}

[DBusInterface("org.freedesktop.Notifications")]
internal interface IFreedesktopNotifications : IDBusObject
{
    Task<uint> NotifyAsync(
        string appName,
        uint replacesId,
        string appIcon,
        string summary,
        string body,
        string[] actions,
        IDictionary<string, object> hints,
        int expireTimeout
    );

    Task<IDisposable> WatchActionInvokedAsync(Action<(uint id, string actionKey)> handler);
}
