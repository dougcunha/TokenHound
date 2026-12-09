using Tmds.DBus;
using TokenHound.App.UI.Tray;

namespace TokenHound.App.Linux.UI.Tray;

/// <summary>
/// Implements <c>com.canonical.dbusmenu</c> so Wayland StatusNotifier hosts render TokenHound's tray menu.
/// </summary>
internal sealed class DbusMenuObject : IDBusMenu
{
    public static readonly ObjectPath PATH = new("/StatusNotifierMenu");

    private readonly object _sync = new();
    private readonly DBusMenuProperties _properties = new();
    private readonly Dictionary<int, TrayMenuItemKey> _itemIds = [];
    private readonly List<MenuEntryState> _entries = [];
    private uint _revision = 1;
    private int _toggleItemId = -1;

    private event Action<(uint revision, int parent)>? LayoutUpdated;

    private event Action<((int, IDictionary<string, object>)[] updatedProps, (int, string[])[] removedProps)>? ItemsPropertiesUpdated;

    private event Action<PropertyChanges>? PropertiesChanged;

    public event EventHandler? MenuOpening;

    public event EventHandler<TrayMenuItemKey>? MenuItemInvoked;

    public ObjectPath ObjectPath
        => PATH;

    public void Initialize(TrayMenuDescriptor descriptor)
    {

        ArgumentNullException.ThrowIfNull(descriptor);

        lock (_sync)
        {

            _entries.Clear();
            _itemIds.Clear();
            _toggleItemId = -1;

            var nextId = 1;

            foreach (var entry in descriptor.Entries)
            {

                if (entry.PrecededBySeparator)
                {

                    _entries.Add(new MenuEntryState(nextId++, null, string.Empty, IsSeparator: true));
                }

                var itemId = nextId++;
                _entries.Add(new MenuEntryState(itemId, entry.Key, entry.Header, IsSeparator: false));
                _itemIds[itemId] = entry.Key;

                if (entry.Key == TrayMenuItemKey.ToggleNotch)
                    _toggleItemId = itemId;
            }

            _revision++;
        }

        LayoutUpdated?.Invoke((_revision, 0));
    }

    public void UpdateToggleHeader(string header)
    {

        int toggleId;
        uint revision;

        lock (_sync)
        {

            if (_toggleItemId < 0)
                return;

            toggleId = _toggleItemId;

            for (var index = 0; index < _entries.Count; index++)
            {

                if (_entries[index].Id == toggleId)
                {

                    _entries[index] = _entries[index] with { Label = header };

                    break;
                }
            }

            _revision++;
            revision = _revision;
        }

        var updatedProps = new (int, IDictionary<string, object>)[]
        {
            (toggleId, new Dictionary<string, object> { ["label"] = header })
        };

        ItemsPropertiesUpdated?.Invoke((updatedProps, []));
        LayoutUpdated?.Invoke((revision, 0));
    }

    public Task<(uint revision, (int, IDictionary<string, object>, object[]) layout)> GetLayoutAsync(
        int parentId,
        int recursionDepth,
        string[] propertyNames)
    {

        lock (_sync)
        {

            var children = parentId == 0 && recursionDepth != 0
                ? _entries.Select(static e => (object)CreateNode(e)).ToArray()
                : [];

            IDictionary<string, object> rootProps = new Dictionary<string, object>
            {
                ["children-display"] = "submenu"
            };

            return Task.FromResult((_revision, (parentId, rootProps, children)));
        }
    }

    public Task<(int, IDictionary<string, object>)[]> GetGroupPropertiesAsync(
        int[] ids,
        string[] propertyNames)
    {

        lock (_sync)
        {

            var idSet = ids.ToHashSet();
            var result = _entries
                .Where(e => idSet.Contains(e.Id))
                .Select(static e => (e.Id, BuildProperties(e)))
                .ToArray();

            return Task.FromResult(result);
        }
    }

    public Task<object> GetPropertyAsync(int id, string name)
    {

        lock (_sync)
        {

            var entry = _entries.FirstOrDefault(e => e.Id == id);

            if (entry is null)
                return Task.FromResult<object>(string.Empty);

            var props = BuildProperties(entry);

            return Task.FromResult(props.TryGetValue(name, out var val) ? val : string.Empty);
        }
    }

    public Task EventAsync(
        int id,
        string eventId,
        object data,
        uint timestamp)
    {

        if (string.Equals(eventId, "clicked", StringComparison.OrdinalIgnoreCase))
        {

            TrayMenuItemKey key;
            bool found;

            lock (_sync)
                found = _itemIds.TryGetValue(id, out key);

            if (found)
                MenuItemInvoked?.Invoke(this, key);
        }

        return Task.CompletedTask;
    }

    public async Task<int[]> EventGroupAsync((int, string, object, uint)[] events)
    {

        foreach (var (id, eventId, data, timestamp) in events)
        {

            await EventAsync(
                id,
                eventId,
                data,
                timestamp
            ).ConfigureAwait(false);
        }

        return [];
    }

    public Task<bool> AboutToShowAsync(int id)
    {

        if (id == 0)
            MenuOpening?.Invoke(this, EventArgs.Empty);

        return Task.FromResult(true);
    }

    public Task<(int[] updatesNeeded, int[] idErrors)> AboutToShowGroupAsync(int[] ids)
    {

        if (ids.Contains(0))
            MenuOpening?.Invoke(this, EventArgs.Empty);

        return Task.FromResult((ids.Contains(0) ? new[] { 0 } : Array.Empty<int>(), Array.Empty<int>()));
    }

    public Task<IDisposable> WatchLayoutUpdatedAsync(Action<(uint revision, int parent)> handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(LayoutUpdated),
            handler
        );

    public Task<IDisposable> WatchItemsPropertiesUpdatedAsync(
        Action<((int, IDictionary<string, object>)[] updatedProps, (int, string[])[] removedProps)> handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(ItemsPropertiesUpdated),
            handler
        );

    public Task<object> GetAsync(string prop)
        => Task.FromResult<object>(prop switch
        {
            nameof(DBusMenuProperties.Version) => _properties.Version,
            nameof(DBusMenuProperties.TextDirection) => _properties.TextDirection,
            nameof(DBusMenuProperties.Status) => _properties.Status,
            nameof(DBusMenuProperties.IconThemePath) => _properties.IconThemePath,
            _ => string.Empty
        });

    public Task<DBusMenuProperties> GetAllAsync()
        => Task.FromResult(_properties);

    public Task SetAsync(string prop, object val)
        => Task.CompletedTask;

    public Task<IDisposable> WatchPropertiesAsync(Action<PropertyChanges> handler)
        => SignalWatcher.AddAsync(
            this,
            nameof(PropertiesChanged),
            handler
        );

    private static (int, IDictionary<string, object>, object[]) CreateNode(MenuEntryState entry)
        => (entry.Id, BuildProperties(entry), []);

    private static IDictionary<string, object> BuildProperties(MenuEntryState entry)
    {

        if (entry.IsSeparator)
        {

            return new Dictionary<string, object>
            {
                ["type"] = "separator",
                ["visible"] = true
            };
        }

        return new Dictionary<string, object>
        {
            ["label"] = entry.Label,
            ["enabled"] = true,
            ["visible"] = true
        };
    }

    private sealed record MenuEntryState(int Id, TrayMenuItemKey? Key, string Label, bool IsSeparator);
}
