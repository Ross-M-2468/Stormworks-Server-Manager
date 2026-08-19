using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using StormworksServerManager.App.ViewModels;

namespace StormworksServerManager.App.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is DashboardViewModel oldVm)
            oldVm.ConsoleLines.CollectionChanged -= OnConsoleLinesChanged;
        if (e.NewValue is DashboardViewModel newVm)
            newVm.ConsoleLines.CollectionChanged += OnConsoleLinesChanged;
    }

    private void OnConsoleLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() => ConsoleScrollViewer.ScrollToEnd());
    }
}
