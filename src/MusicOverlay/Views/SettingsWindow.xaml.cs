using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MusicOverlay.ViewModels;

namespace MusicOverlay.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void ThemeCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is string themeName)
        {
            if (DataContext is SettingsViewModel vm)
            {
                vm.Theme = themeName;
            }
        }
    }
}
