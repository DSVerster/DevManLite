using System.Windows;
using DeviceManagerLite.Infrastructure;
using DeviceManagerLite.Services;
using DeviceManagerLite.ViewModels;

namespace DeviceManagerLite;

public partial class MainWindow : Window
{
    public MainWindow(AppSettings settings)
    {
        InitializeComponent();
        TitleBarTheme.Attach(this);

        var viewModel = new MainViewModel(new DialogService(), settings);
        DataContext = viewModel;
        Closed += (_, _) => viewModel.Dispose();
    }
}
