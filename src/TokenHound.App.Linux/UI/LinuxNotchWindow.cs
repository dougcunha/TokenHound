using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using Serilog;
using TokenHound.App.Linux.Interop;
using TokenHound.App.Linux.UI.Graphics;
using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Floating GTK4 layer-shell HUD capsule matching the Windows Bézier notch contour and provider rings.
/// </summary>
internal sealed class LinuxNotchWindow : IDisposable
{
    private const string LAYER_NAMESPACE = "tokenhound-hud";
    private const uint PULSE_INTERVAL_MS = 40;
    private const double BODY_PAD_X = 8.0;
    private const double BODY_PAD_Y = 5.0;
    private const int RING_SPACING = 4;

    private readonly Gtk.ApplicationWindow _window;
    private readonly Gtk.Overlay _rootOverlay;
    private readonly HudContourCanvas _contourCanvas = new();
    private readonly Gtk.Box _ringsBox;
    private readonly NotchViewModel _notchViewModel;
    private readonly HudActionsViewModel _actionsViewModel;
    private readonly HudPlacementService _placement;
    private readonly LayerDragController _dragController;
    private readonly Dictionary<string, ProviderRingWidget> _ringWidgets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Stopwatch _pulseWatch = Stopwatch.StartNew();

    private Action? _hideRequested;
    private int _exclusiveZone;
    private bool _layerShellActive;
    private uint _pulseTimerId;
    private bool _disposed;

    public LinuxNotchWindow(
        Gtk.Application application,
        NotchViewModel notchViewModel,
        HudActionsViewModel actionsViewModel,
        HudPlacementService placement,
        LinuxDisplayCatalog displays)
    {

        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(notchViewModel);
        ArgumentNullException.ThrowIfNull(actionsViewModel);
        ArgumentNullException.ThrowIfNull(placement);
        ArgumentNullException.ThrowIfNull(displays);

        _notchViewModel = notchViewModel;
        _actionsViewModel = actionsViewModel;
        _placement = placement;

        _window = Gtk.ApplicationWindow.New(application);
        _window.Title = ApplicationInfo.DEFAULT_NAME;
        _window.Decorated = false;
        _window.Resizable = false;
        _window.AddCssClass("hud-window");

        _ringsBox = Gtk.Box.New(Gtk.Orientation.Horizontal, RING_SPACING);
        _ringsBox.SetHalign(Gtk.Align.Start);
        _ringsBox.SetValign(Gtk.Align.Start);

        _rootOverlay = Gtk.Overlay.New();
        _rootOverlay.SetChild(_contourCanvas.Area);
        _rootOverlay.AddOverlay(_ringsBox);
        _window.SetChild(_rootOverlay);

        _dragController = new LayerDragController(
            _window,
            _rootOverlay,
            _ringsBox,
            placement,
            displays,
            UpdateContourLayout
        );

        InitializeLayerShell();
        SyncRings();
        _notchViewModel.Rings.CollectionChanged += OnRingsCollectionChanged;
        HudScale.Current.PropertyChanged += OnHudScaleChanged;
        HudBackdropPreference.Current.PropertyChanged += OnBackdropChanged;
        AttachContextMenu();
        StartPulseTimer();
    }

    public Action? HideRequested
    {
        get
            => _hideRequested;
        set
            => _hideRequested = value;
    }

    public void ShowNotch()
    {

        UpdateContourLayout();
        _window.Present();
    }

    public void HideNotch()
        => _window.Hide();

    public HudPlacementContext CreatePlacementContext()
        => _dragController.CreatePlacementContext();

    /// <inheritdoc />
    public void Dispose()
    {

        if (_disposed)
            return;

        _disposed = true;
        _notchViewModel.Rings.CollectionChanged -= OnRingsCollectionChanged;
        HudScale.Current.PropertyChanged -= OnHudScaleChanged;
        HudBackdropPreference.Current.PropertyChanged -= OnBackdropChanged;
        StopPulseTimer();

        foreach (var widget in _ringWidgets.Values)
            widget.Dispose();

        _ringWidgets.Clear();
        _dragController.Dispose();
        _window.Destroy();
    }

    private void InitializeLayerShell()
    {

        try
        {

            if (!GtkLayerShell.IsSupported())
            {

                Log.Warning("gtk4-layer-shell is not supported in this session; running as regular window");

                return;
            }

            GtkLayerShell.InitForWindow(_window);
            GtkLayerShell.SetNamespace(_window, LAYER_NAMESPACE);
            GtkLayerShell.SetLayer(_window, LayerShellLayer.Overlay);
            GtkLayerShell.SetKeyboardMode(_window, LayerShellKeyboardMode.None);
            GtkLayerShell.SetExclusiveZone(_window, _exclusiveZone);

            _layerShellActive = true;
            _dragController.EnableLayerShell();
        }
        catch (DllNotFoundException ex)
        {

            Log.Warning(ex, "libgtk4-layer-shell.so.0 not loaded; set LD_PRELOAD to enable Wayland overlay");
        }
    }

    private void OnRingsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {

        SyncRings();
        UpdateContourLayout();
    }

    private void OnBackdropChanged(object? sender, PropertyChangedEventArgs e)
        => _contourCanvas.Area.QueueDraw();

    private void OnHudScaleChanged(object? sender, PropertyChangedEventArgs e)
    {

        foreach (var widget in _ringWidgets.Values)
            widget.RefreshScale();

        UpdateContourLayout();
    }

    private void SyncRings()
    {

        var desiredIds = _notchViewModel.Rings
            .Select(static r => r.ProviderId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var staleId in _ringWidgets.Keys.Where(id => !desiredIds.Contains(id)).ToList())
        {

            var stale = _ringWidgets[staleId];
            _ringsBox.Remove(stale.Area);
            stale.Dispose();
            _ringWidgets.Remove(staleId);
        }

        foreach (var ringVm in _notchViewModel.Rings)
        {

            if (_ringWidgets.ContainsKey(ringVm.ProviderId))
                continue;

            var widget = new ProviderRingWidget(ringVm);
            _ringWidgets[ringVm.ProviderId] = widget;
            _ringsBox.Append(widget.Area);
        }
    }

    private void UpdateContourLayout()
    {

        if (_disposed)
            return;

        var mode = _placement.Mode;
        var scale = HudScale.Current.Factor;
        var count = Math.Max(1, _notchViewModel.Rings.Count);
        var isVertical = mode is HudDockMode.LeftEdge or HudDockMode.RightEdge;
        _ringsBox.SetSpacing((int)Math.Round(RING_SPACING * scale));

        var ringsExtent = (count * ProviderRingWidget.BASE_SIZE) + ((count - 1) * RING_SPACING);
        var bodyWidth = (isVertical ? ProviderRingWidget.BASE_SIZE : ringsExtent) + (BODY_PAD_X * 2.0);
        var bodyHeight = (isVertical ? ringsExtent : ProviderRingWidget.BASE_SIZE) + (BODY_PAD_Y * 2.0);

        var (_, originX, originY) = _contourCanvas.UpdateLayout(mode, bodyWidth, bodyHeight);

        _ringsBox.SetMarginStart((int)Math.Round(originX + (BODY_PAD_X * scale)));
        _ringsBox.SetMarginTop((int)Math.Round(originY + (BODY_PAD_Y * scale)));
    }

    private void AttachContextMenu()
    {

        var rightClick = Gtk.GestureClick.New();
        rightClick.Button = 3;
        rightClick.OnPressed += (_, _) =>
        {
            var popover = NotchContextMenu.Build(
                _ringsBox,
                _placement.Mode,
                _exclusiveZone == -1,
                _actionsViewModel,
                _dragController.SelectMode,
                ToggleExclusiveZone,
                () => _hideRequested?.Invoke()
            );
            popover.Popup();
        };

        _rootOverlay.AddController(rightClick);
    }

    private void ToggleExclusiveZone()
    {

        _exclusiveZone = _exclusiveZone == 0 ? -1 : 0;

        if (_layerShellActive)
            GtkLayerShell.SetExclusiveZone(_window, _exclusiveZone);
    }

    private void StartPulseTimer()
    {

        _pulseTimerId = GLib.Functions.TimeoutAdd(
            0,
            PULSE_INTERVAL_MS,
            () =>
            {
                if (_disposed)
                    return false;

                var hasBusy = _ringWidgets.Values.Any(static w => w.IsBusy);

                if (!hasBusy)
                    return true;

                var phase = _pulseWatch.Elapsed.TotalSeconds * Math.PI / 0.6;
                var opacity = 0.25 + (0.75 * (0.5 + (0.5 * Math.Sin(phase))));

                foreach (var widget in _ringWidgets.Values)
                    widget.SetPulseOpacity(opacity);

                return true;
            }
        );
    }

    private void StopPulseTimer()
    {

        if (_pulseTimerId == 0)
            return;

        GLib.Functions.SourceRemove(_pulseTimerId);
        _pulseTimerId = 0;
    }
}
