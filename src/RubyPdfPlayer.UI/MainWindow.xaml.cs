using System.Windows;
using RubyPdfPlayer.UI.ViewModels;

namespace RubyPdfPlayer.UI;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // The user may have unsaved changes in the editor.
        Closing += (_, e) => e.Cancel = !viewModel.CanClose();

        ContentRendered += (_, _) => viewModel.StartCommand.Execute(null);

        // Also the first time the window is shown. Finds exercises added or deleted outside the application.
        Activated += (_, _) =>
        {
            if (viewModel.RefreshExercisesCommand.CanExecute(null))
            {
                viewModel.RefreshExercisesCommand.Execute(null);
            }
        };
    }
}
