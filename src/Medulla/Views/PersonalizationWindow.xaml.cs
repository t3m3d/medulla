using System.Windows;
using System.Windows.Input;
using Medulla.Services;
using Medulla.ViewModels;

namespace Medulla.Views;

public partial class PersonalizationWindow : Window
{
    public PersonalizationWindow(AppearanceManager appearance)
    {
        InitializeComponent();
        DataContext = new PersonalizationViewModel(appearance);
    }

    private void OnHeaderMouseDown(object sender, MouseButtonEventArgs args)
    {
        _ = sender;
        if (args.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnDoneClick(object sender, RoutedEventArgs args)
    {
        _ = sender;
        _ = args;
        Close();
    }
}
