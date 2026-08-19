using System.Windows;
using StormworksServerManager.App.ViewModels;

namespace StormworksServerManager.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        Closing += (_, _) => _viewModel.Shutdown();
    }
}
