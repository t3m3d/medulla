using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Medulla.Models;
using Medulla.Native;
using Medulla.Services;
using Medulla.ViewModels;

namespace Medulla.Views;

public partial class TaskbarWindow : Window
{
    private const int WmDisplayChange = 0x007E;
    private const int WmDpiChanged = 0x02E0;
    private readonly DisplayInfo _display;
    private readonly TaskbarViewModel _viewModel;
    private readonly AppearanceManager _appearance;
    private AppBarManager? _appBar;
    private HwndSource? _source;

    public TaskbarWindow(DisplayInfo display, TaskbarViewModel viewModel)
    {
        _display = display ?? throw new ArgumentNullException(nameof(display));
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _appearance = AppearanceManager.Current
            ?? throw new InvalidOperationException("Appearance services must be initialized before taskbar windows.");
        DataContext = viewModel;
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        SizeChanged += OnSizeChanged;
        Closed += OnClosed;
        _appearance.Changed += OnAppearanceChanged;
        ApplyAppearance();
    }

    public long DisplayHandle => _display.Handle;

    private void OnSourceInitialized(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        var helper = new WindowInteropHelper(this);
        _source = HwndSource.FromHwnd(helper.Handle);
        _source?.AddHook(WindowProcedure);
        _appBar = new AppBarManager(helper.Handle, _display, () => _appearance.ReservedHeightDip);
        _appBar.Register();
        UpdateCapacity();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        _ = sender;
        _ = args;
        UpdateCapacity();
    }

    private void UpdateCapacity()
    {
        var availableWidth = ActualWidth > 0 ? ActualWidth : _display.Width * 96d / _display.DpiX;
        var itemWidth = 60 * _appearance.CurrentSettings.Scale;
        var capacity = (int)Math.Floor((availableWidth - 220) / itemWidth);
        _viewModel.UpdateCapacity(Math.Clamp(capacity, 1, 18));
    }

    private IntPtr WindowProcedure(IntPtr windowHandle, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        _ = windowHandle;
        _ = lParam;
        if (_appBar?.HandleMessage(message, wParam) == true)
        {
            handled = true;
            return IntPtr.Zero;
        }

        if (message is WmDisplayChange or WmDpiChanged)
        {
            _appBar?.Reposition();
            UpdateCapacity();
        }

        return IntPtr.Zero;
    }

    private void OnLauncherOpened(object sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        Activate();
        LauncherSearchBox.Focus();
        LauncherSearchBox.SelectAll();
    }

    private void OnAppearanceChanged(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        ApplyAppearance();
    }

    private void ApplyAppearance()
    {
        var settings = _appearance.CurrentSettings;
        DockSurface.HorizontalAlignment = settings.Alignment switch
        {
            "Left" => HorizontalAlignment.Left,
            "Right" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        DockSurface.Margin = settings.Alignment switch
        {
            "Left" => new Thickness(12, 0, 0, 0),
            "Right" => new Thickness(0, 0, 12, 0),
            _ => new Thickness(0)
        };
        DockSurface.CornerRadius = new CornerRadius(settings.CornerRadius);
        DockSurface.LayoutTransform = new ScaleTransform(settings.Scale, settings.Scale);
        DockSurface.Background = (Brush)Application.Current.FindResource("SurfaceBrush");
        DockSurface.BorderBrush = (Brush)Application.Current.FindResource("DockBorderBrush");
        UpdateCapacity();
        _appBar?.Reposition();
    }

    private void OnClosed(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        _appearance.Changed -= OnAppearanceChanged;
        _source?.RemoveHook(WindowProcedure);
        _appBar?.Dispose();
        _viewModel.Dispose();
    }
}
