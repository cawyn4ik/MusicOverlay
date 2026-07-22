using System.Windows;
using MusicOverlay.ViewModels;

namespace MusicOverlay.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
