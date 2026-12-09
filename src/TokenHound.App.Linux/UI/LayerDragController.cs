using TokenHound.App.Linux.Interop;
using TokenHound.App.Presentation;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Synchronizes <see cref="HudPlacementService"/> state with <c>gtk4-layer-shell</c> anchors and mouse-drag positioning.
/// </summary>
internal sealed class LayerDragController : IDisposable
{
    private const int SNAP_DISTANCE = 16;
    private const uint DRAG_TICK_INTERVAL_MS = 16;

    private readonly Gtk.ApplicationWindow _window;
    private readonly Gtk.Widget _dragTarget;
    private readonly Gtk.Box _ringsBox;
    private readonly HudPlacementService _placement;
    private readonly LinuxDisplayCatalog _displays;
    private readonly Action _layoutChanged;

    private bool _layerShellActive;
    private int _marginX;
    private int _marginY;
    private bool _isDragging;
    private bool _hasPendingMove;
    private double _pendingOffsetX;
    private double _pendingOffsetY;
    private uint _dragTimerId;
    private bool _disposed;

    public LayerDragController(
        Gtk.ApplicationWindow window,
        Gtk.Widget dragTarget,
        Gtk.Box ringsBox,
        HudPlacementService placement,
        LinuxDisplayCatalog displays,
        Action layoutChanged)
    {

        _window = window;
        _dragTarget = dragTarget;
        _ringsBox = ringsBox;
        _placement = placement;
        _displays = displays;
        _layoutChanged = layoutChanged;

        _placement.Changed += OnPlacementChanged;
        _window.OnMap += OnWindowMapped;
        _window.OnDestroy += OnWindowDestroyed;

        AttachDragGesture();
    }

    public void EnableLayerShell()
    {

        _layerShellActive = true;
        ApplyCurrentPlacement();
    }

    public void SelectMode(HudDockMode mode)
    {

        var context = CreatePlacementContext();
        _placement.SelectMode(mode, context);
    }

    public HudPlacementContext CreatePlacementContext()
        => new()
        {
            Displays = _displays.GetDisplays(),
            Hosting = _displays.GetDisplays().FirstOrDefault(),
            Left = _marginX,
            Top = _marginY
        };

    /// <inheritdoc />
    public void Dispose()
    {

        if (_disposed)
            return;

        _disposed = true;
        _placement.Changed -= OnPlacementChanged;
        _window.OnMap -= OnWindowMapped;
        _window.OnDestroy -= OnWindowDestroyed;
        StopDragTimer();
    }

    private void OnPlacementChanged(object? sender, EventArgs e)
        => ApplyCurrentPlacement();

    private void OnWindowMapped(Gtk.Widget sender, EventArgs e)
        => ScheduleRecenter();

    private void OnWindowDestroyed(Gtk.Widget sender, EventArgs e)
        => StopDragTimer();

    private void ApplyCurrentPlacement()
    {

        var settings = _placement.Current;
        var mode = settings.ResolveMode().Mode;

        LayerDockLayout.UpdateOrientation(_ringsBox, mode);
        _layoutChanged();

        if (!_layerShellActive)
            return;

        var monitor = _displays.FindMonitor(settings.Display?.DevicePath);
        GtkLayerShell.SetMonitor(_window, monitor);
        LayerDockLayout.ApplyAnchors(_window, mode);

        (_marginX, _marginY) = LayerDockLayout.ResolveInitialMargins(_window, settings, mode);
        LayerDockLayout.ApplyMargins(_window, mode, _marginX, _marginY);
        ScheduleRecenter();
    }

    private void AttachDragGesture()
    {

        var drag = Gtk.GestureDrag.New();
        drag.Button = 1;
        drag.OnDragBegin += OnDragBegin;
        drag.OnDragUpdate += OnDragUpdate;
        drag.OnDragEnd += OnDragEnd;

        _dragTarget.AddController(drag);
    }

    private void OnDragBegin(Gtk.GestureDrag sender, Gtk.GestureDrag.DragBeginSignalArgs args)
    {

        if (!_layerShellActive)
            return;

        _isDragging = true;
        _hasPendingMove = false;
        _pendingOffsetX = 0.0;
        _pendingOffsetY = 0.0;
        StartDragTimer();
    }

    private void OnDragUpdate(Gtk.GestureDrag sender, Gtk.GestureDrag.DragUpdateSignalArgs args)
    {

        if (!_isDragging)
            return;

        _pendingOffsetX = args.OffsetX;
        _pendingOffsetY = args.OffsetY;
        _hasPendingMove = true;
    }

    private void OnDragEnd(Gtk.GestureDrag sender, Gtk.GestureDrag.DragEndSignalArgs args)
    {

        if (!_isDragging)
            return;

        _isDragging = false;
        StopDragTimer();
        FlushPendingDragMove();
        PersistDropPosition();
    }

    private void StartDragTimer()
    {

        StopDragTimer();

        _dragTimerId = GLib.Functions.TimeoutAdd(
            0,
            DRAG_TICK_INTERVAL_MS,
            () =>
            {
                if (!_isDragging || _disposed)
                    return false;

                FlushPendingDragMove();

                return true;
            }
        );
    }

    private void StopDragTimer()
    {

        if (_dragTimerId == 0)
            return;

        GLib.Functions.SourceRemove(_dragTimerId);
        _dragTimerId = 0;
    }

    private void FlushPendingDragMove()
    {

        if (!_hasPendingMove || !_layerShellActive)
            return;

        var dx = (int)Math.Round(_pendingOffsetX);
        var dy = (int)Math.Round(_pendingOffsetY);

        if (dx == 0 && dy == 0)
            return;

        _hasPendingMove = false;
        _pendingOffsetX = 0.0;
        _pendingOffsetY = 0.0;

        var mode = _placement.Mode;
        var (maxX, maxY) = LayerScreenBounds.GetMaxMargins(_window);

        if (mode is HudDockMode.LeftEdge or HudDockMode.RightEdge)
        {

            _marginY = Math.Clamp(_marginY + dy, 0, maxY);
            GtkLayerShell.SetMargin(_window, LayerShellEdge.Top, _marginY);

            return;
        }

        _marginX = Math.Clamp(_marginX + dx, 0, maxX);
        GtkLayerShell.SetMargin(_window, LayerShellEdge.Left, _marginX);

        if (mode == HudDockMode.Free)
        {

            _marginY = Math.Clamp(_marginY + dy, 0, maxY);
            GtkLayerShell.SetMargin(_window, LayerShellEdge.Top, _marginY);
        }
    }

    private void PersistDropPosition()
    {

        var mode = _placement.Mode;

        if (mode == HudDockMode.Free)
        {

            _placement.RecordDrag(_marginX, _marginY);

            return;
        }

        var (maxX, maxY) = LayerScreenBounds.GetMaxMargins(_window);

        if (mode is HudDockMode.LeftEdge or HudDockMode.RightEdge)
        {

            var centerY = maxY / 2;

            if (Math.Abs(_marginY - centerY) <= SNAP_DISTANCE)
                _marginY = centerY;

            var normalizedY = maxY > 0 ? (double)_marginY / maxY : 0.5;
            _placement.RecordEdgeDrag(normalizedY);

            return;
        }

        var centerX = maxX / 2;

        if (Math.Abs(_marginX - centerX) <= SNAP_DISTANCE)
            _marginX = centerX;

        var normalizedX = maxX > 0 ? (double)_marginX / maxX : 0.5;
        _placement.RecordEdgeDrag(normalizedX);
    }

    private void ScheduleRecenter()
    {

        GLib.Functions.IdleAdd(
            0,
            () =>
            {
                if (_isDragging || !_layerShellActive || _disposed)
                    return false;

                var settings = _placement.Current;
                var mode = settings.ResolveMode().Mode;
                (_marginX, _marginY) = LayerDockLayout.ResolveInitialMargins(_window, settings, mode);
                LayerDockLayout.ApplyMargins(_window, mode, _marginX, _marginY);

                return false;
            }
        );
    }
}
