using System.Windows.Input;
using Medulla.Services;

namespace Medulla.ViewModels;

public sealed class PersonalizationViewModel : ObservableObject
{
    private readonly AppearanceManager _appearance;
    private bool _transparencyEnabled;
    private double _opacity;
    private double _scale;
    private double _cornerRadius;
    private string _alignment = "Center";
    private string _accentColor = string.Empty;

    public PersonalizationViewModel(AppearanceManager appearance)
    {
        _appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        CerebrumCommand = new RelayCommand(() => SetTheme("Cerebrum"));
        KryptonCommand = new RelayCommand(() => SetTheme("Krypton"));
        GraphiteCommand = new RelayCommand(() => SetTheme("Graphite"));
        FrostCommand = new RelayCommand(() => SetTheme("Frost"));
        ResetCommand = new RelayCommand(() =>
        {
            _appearance.Reset();
            Synchronize();
        });
        Synchronize();
    }

    public ICommand CerebrumCommand { get; }

    public ICommand KryptonCommand { get; }

    public ICommand GraphiteCommand { get; }

    public ICommand FrostCommand { get; }

    public ICommand ResetCommand { get; }

    public bool TransparencyEnabled
    {
        get => _transparencyEnabled;
        set
        {
            if (SetProperty(ref _transparencyEnabled, value))
            {
                _appearance.Update(settings => settings with { TransparencyEnabled = value });
            }
        }
    }

    public double Opacity
    {
        get => _opacity;
        set
        {
            if (SetProperty(ref _opacity, value))
            {
                _appearance.Update(settings => settings with { Opacity = value });
            }
        }
    }

    public double Scale
    {
        get => _scale;
        set
        {
            if (SetProperty(ref _scale, value))
            {
                _appearance.Update(settings => settings with { Scale = value });
            }
        }
    }

    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (SetProperty(ref _cornerRadius, value))
            {
                _appearance.Update(settings => settings with { CornerRadius = value });
            }
        }
    }

    public string Alignment
    {
        get => _alignment;
        set
        {
            if (SetProperty(ref _alignment, value))
            {
                _appearance.Update(settings => settings with { Alignment = value });
            }
        }
    }

    public string AccentColor
    {
        get => _accentColor;
        set
        {
            if (!SetProperty(ref _accentColor, value) || !AppearanceManager.IsValidAccent(value))
            {
                return;
            }

            _appearance.Update(settings => settings with { AccentColor = value });
        }
    }

    private void SetTheme(string theme)
    {
        _appearance.ApplyPreset(theme);
        Synchronize();
    }

    private void Synchronize()
    {
        var settings = _appearance.CurrentSettings;
        _transparencyEnabled = settings.TransparencyEnabled;
        _opacity = settings.Opacity;
        _scale = settings.Scale;
        _cornerRadius = settings.CornerRadius;
        _alignment = settings.Alignment;
        _accentColor = settings.AccentColor ?? string.Empty;
        OnPropertyChanged(nameof(TransparencyEnabled));
        OnPropertyChanged(nameof(Opacity));
        OnPropertyChanged(nameof(Scale));
        OnPropertyChanged(nameof(CornerRadius));
        OnPropertyChanged(nameof(Alignment));
        OnPropertyChanged(nameof(AccentColor));
    }
}
