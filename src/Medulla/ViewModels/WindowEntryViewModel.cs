using System.Windows.Input;
using Medulla.Core.Models;
using Medulla.Native;

namespace Medulla.ViewModels;

public sealed class WindowEntryViewModel
{
    public WindowEntryViewModel(WindowSnapshot snapshot, IWindowNativeApi nativeApi, Action dismiss)
    {
        Title = snapshot.Title;
        IsMinimized = snapshot.IsMinimized;
        ActivateCommand = new RelayCommand(() =>
        {
            dismiss();
            nativeApi.Activate(snapshot.Handle);
        });
        CloseCommand = new RelayCommand(() =>
        {
            dismiss();
            nativeApi.Close(snapshot.Handle);
        });
    }

    public string Title { get; }

    public bool IsMinimized { get; }

    public ICommand ActivateCommand { get; }

    public ICommand CloseCommand { get; }
}
