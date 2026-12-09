using System.ComponentModel;
using TokenHound.App.ViewModels;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Modeless dark GTK4 update dialog bound to <see cref="UpdateViewModel"/>.
/// </summary>
internal sealed class UpdateDialog
{
    private const uint PULSE_INTERVAL_MS = 120;

    private readonly Gtk.Application _application;
    private readonly Action<Action> _dispatch;

    private Gtk.Window? _window;
    private UpdateViewModel? _viewModel;
    private UpdateDialogView? _view;
    private uint _pulseTimerId;

    public UpdateDialog(Gtk.Application application, Action<Action> dispatch)
    {

        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(dispatch);

        _application = application;
        _dispatch = dispatch;
    }

    public UpdateViewModel Show(Func<UpdateViewModel> factory)
    {

        ArgumentNullException.ThrowIfNull(factory);

        if (_window is not null && _viewModel is not null)
        {

            _window.Present();

            return _viewModel;
        }

        _viewModel = factory();
        _view = new UpdateDialogView(_viewModel);

        _window = Gtk.Window.New();
        _window.SetApplication(_application);
        _window.Title = "TokenHound Updates";
        _window.SetDefaultSize(460, -1);
        _window.Resizable = false;
        _window.AddCssClass("th-dialog");
        _window.SetChild(_view.Root);

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.CloseRequested += OnCloseRequested;
        _window.OnCloseRequest += OnWindowCloseRequest;

        SyncUi();
        _window.Present();

        return _viewModel;
    }

    public void Close()
        => _window?.Close();

    private void SyncUi()
    {

        if (_viewModel is null || _view is null)
            return;

        _view.Sync(_viewModel);
        SyncProgress(_viewModel, _view.ProgressBar);
    }

    private void SyncProgress(UpdateViewModel vm, Gtk.ProgressBar bar)
    {

        var indeterminate = vm.IsChecking || vm.IsApplying;
        bar.SetVisible(indeterminate || vm.IsDownloading);

        if (indeterminate)
        {

            StartPulseTimer();

            return;
        }

        StopPulseTimer();

        if (vm.IsDownloading)
            bar.SetFraction(Math.Clamp(vm.ProgressPercent / 100.0, 0.0, 1.0));
    }

    private void StartPulseTimer()
    {

        if (_pulseTimerId != 0)
            return;

        _pulseTimerId = GLib.Functions.TimeoutAdd(
            0,
            PULSE_INTERVAL_MS,
            () =>
            {
                if (_view is null || _viewModel is null || !(_viewModel.IsChecking || _viewModel.IsApplying))
                {
                    _pulseTimerId = 0;

                    return false;
                }

                _view.ProgressBar.Pulse();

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

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        => _dispatch(SyncUi);

    private void OnCloseRequested(object? sender, EventArgs e)
        => _dispatch(() => _window?.Close());

    private bool OnWindowCloseRequest(Gtk.Window sender, EventArgs args)
    {

        StopPulseTimer();

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.CloseRequested -= OnCloseRequested;
            _viewModel.Dispose();
        }

        _viewModel = null;
        _view = null;
        _window = null;

        return false;
    }
}
