using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace EvoNote.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        Loaded += (_, _) => DisableStylusFeedback(this);
    }

    private void InkSurface_StrokeCreated(object sender, StrokeCreatedEventArgs e)
    {
        _viewModel.AddStroke(e.Stroke);
    }

    private void InkSurface_StrokeErased(object sender, StrokeErasedEventArgs e)
    {
        _viewModel.RemoveStroke(e.StrokeId);
    }

    private void InkSurface_StrokeSelectionChanged(object sender, StrokeSelectionChangedEventArgs e)
    {
        _viewModel.SetSelection(e.StrokeIds);
    }

    private void InkSurface_StrokeSelectionMoved(object sender, StrokeSelectionMovedEventArgs e)
    {
        _viewModel.MoveSelectedStrokes(e.StrokeIds, e.DeltaX, e.DeltaY);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximizeRestore();
            return;
        }

        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e)
    {
        ToggleMaximizeRestore();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ToggleMaximizeRestore()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private static void DisableStylusFeedback(DependencyObject root)
    {
        Stylus.SetIsPressAndHoldEnabled(root, false);
        Stylus.SetIsFlicksEnabled(root, false);
        Stylus.SetIsTapFeedbackEnabled(root, false);
        Stylus.SetIsTouchFeedbackEnabled(root, false);

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DisableStylusFeedback(VisualTreeHelper.GetChild(root, index));
        }
    }
}
