using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PDFPageForge.App.ViewModels;

namespace PDFPageForge.App;

public partial class MainWindow : Window
{
    private const string PageDragFormat = "PDFPageForge.PageItem";
    private Point _dragStartPoint;
    private PageItemViewModel? _draggedItem;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closed += (_, _) => viewModel.Dispose();
    }

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (ViewModel.SelectAllCommand.CanExecute(null))
            {
                ViewModel.SelectAllCommand.Execute(null);
            }
            e.Handled = true;
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.Handled = true;
            await ViewModel.ImportDroppedFilesAsync(files);
        }
    }

    private void PagesListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            _draggedItem = null;
            return;
        }

        // Do not initiate drag-and-drop when clicking a CheckBox.
        if (FindAncestor<CheckBox>(e.OriginalSource as DependencyObject) is not null)
        {
            _draggedItem = null;
            return;
        }

        _dragStartPoint = e.GetPosition(null);
        ListBoxItem? listBoxItem = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        _draggedItem = listBoxItem?.DataContext as PageItemViewModel;
    }

    private void PagesListBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _draggedItem is null)
        {
            return;
        }

        Point currentPos = e.GetPosition(null);
        Vector diff = _dragStartPoint - currentPos;

        if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
        {
            var data = new DataObject(PageDragFormat, _draggedItem);
            DragDrop.DoDragDrop(PagesListBox, data, DragDropEffects.Move);
            _draggedItem = null;
        }
    }

    private void PagesListBox_DragOver(object sender, DragEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (e.Data.GetDataPresent(PageDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private async void PagesListBox_Drop(object sender, DragEventArgs e)
    {
        if (ViewModel.IsBusy)
        {
            return;
        }

        if (e.Data.GetDataPresent(PageDragFormat) &&
            e.Data.GetData(PageDragFormat) is PageItemViewModel sourceItem)
        {
            e.Handled = true;

            int oldIndex = ViewModel.Pages.IndexOf(sourceItem);
            if (oldIndex < 0)
            {
                return;
            }

            ListBoxItem? targetContainer = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            int newIndex = targetContainer?.DataContext is PageItemViewModel targetItem
                ? ViewModel.Pages.IndexOf(targetItem)
                : ViewModel.Pages.Count - 1;

            if (newIndex >= 0 && oldIndex != newIndex)
            {
                ViewModel.MovePage(oldIndex, newIndex);
            }
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.Handled = true;
            await ViewModel.ImportDroppedFilesAsync(files);
        }
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
