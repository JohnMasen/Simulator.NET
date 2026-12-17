using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using NuralGridTest.WinUI.Simulation;
using NuralGridTest.WinUI.ViewModels;

namespace NuralGridTest.WinUI.Views;

internal sealed class WeightMatrixDialog : ContentDialog
{
    private readonly Grid matrixGrid = new() { RowSpacing = 4, ColumnSpacing = 4 };
    public WeightMatrixEditorViewModel Editor { get; }
    public WeightMatrix? Matrix { get; private set; }

    public WeightMatrixDialog(WeightMatrix matrix)
    {
        Editor = new WeightMatrixEditorViewModel(matrix);
        Title = "ModifyWeightMatrix";
        PrimaryButtonText = "Save";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;
        Resources["ContentDialogMaxWidth"] = 1100d;
        var panel = new StackPanel { Spacing = 12, MinWidth = 500, MaxWidth = 1000 };
        var dimensions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        dimensions.Children.Add(CreateDimension("Rows", nameof(Editor.Rows), "WeightMatrixRowsInput"));
        dimensions.Children.Add(CreateDimension("Columns", nameof(Editor.Columns), "WeightMatrixColumnsInput"));
        dimensions.Children.Add(new Button { Content = "Resize matrix", Command = Editor.ResizeCommand, VerticalAlignment = VerticalAlignment.Bottom });
        var randomize = new Button { Content = "Randomize 0-1", Command = Editor.RandomizeCommand, VerticalAlignment = VerticalAlignment.Bottom };
        AutomationProperties.SetAutomationId(randomize, "RandomizeWeightMatrixButton");
        dimensions.Children.Add(randomize);
        panel.Children.Add(dimensions);
        panel.Children.Add(new TextBlock
        {
            Text = "Each cell receives an independent copy of this initial template. Resize preserves overlapping entries and randomly fills new entries. Save applies to future experiments; Cancel discards all edits.",
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new ScrollViewer
        {
            Content = matrixGrid,
            MaxHeight = 340,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        });
        var validation = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false, Title = "Invalid weight matrix" };
        validation.SetBinding(InfoBar.IsOpenProperty, Bind(Editor, nameof(Editor.HasValidationError)));
        validation.SetBinding(InfoBar.MessageProperty, Bind(Editor, nameof(Editor.ValidationMessage)));
        AutomationProperties.SetAutomationId(validation, "WeightMatrixValidationInfo");
        panel.Children.Add(validation);
        Content = panel;
        BuildMatrix();
        Editor.PropertyChanged += Editor_PropertyChanged;
        Closed += (_, _) => Editor.PropertyChanged -= Editor_PropertyChanged;
        PrimaryButtonClick += (_, args) =>
        {
            Matrix = Editor.CreateMatrix();
            args.Cancel = Matrix is null;
        };
    }

    private void Editor_PropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Editor.Entries)) BuildMatrix();
    }

    private void BuildMatrix()
    {
        matrixGrid.Children.Clear();
        matrixGrid.RowDefinitions.Clear();
        matrixGrid.ColumnDefinitions.Clear();
        matrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        matrixGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int column = 0; column < Editor.MatrixColumns; column++)
        {
            matrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            Add(new TextBlock { Text = (column + 1).ToString(), HorizontalAlignment = HorizontalAlignment.Center }, 0, column + 1);
        }
        for (int row = 0; row < Editor.MatrixRows; row++)
        {
            matrixGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Add(new TextBlock { Text = (row + 1).ToString(), VerticalAlignment = VerticalAlignment.Center }, row + 1, 0);
        }
        foreach (var entry in Editor.Entries)
        {
            var box = new NumberBox { Minimum = 0, Maximum = 1, SmallChange = 0.01 };
            box.SetBinding(NumberBox.ValueProperty, Bind(entry, nameof(entry.Value), BindingMode.TwoWay));
            AutomationProperties.SetAutomationId(box, $"WeightMatrixCell_{entry.Row}_{entry.Column}");
            AutomationProperties.SetName(box, $"Row {entry.Row}, column {entry.Column}");
            Add(box, entry.Row, entry.Column);
        }
    }

    private void Add(FrameworkElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        matrixGrid.Children.Add(element);
    }

    private NumberBox CreateDimension(string header, string property, string id)
    {
        var box = new NumberBox { Header = header, Minimum = 1, Maximum = WeightMatrix.MaximumDimension, Width = 120 };
        box.SetBinding(NumberBox.ValueProperty, Bind(Editor, property, BindingMode.TwoWay));
        AutomationProperties.SetAutomationId(box, id);
        return box;
    }

    private static Binding Bind(object source, string property, BindingMode mode = BindingMode.OneWay)
        => new() { Source = source, Path = new PropertyPath(property), Mode = mode };
}
