using System.Windows;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI;

/// <summary>The settings window.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Saved += () => DialogResult = true;
    }
}
