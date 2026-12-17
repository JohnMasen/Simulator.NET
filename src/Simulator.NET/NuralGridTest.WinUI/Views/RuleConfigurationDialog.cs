using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using NuralGridTest.WinUI.ViewModels;

namespace NuralGridTest.WinUI.Views;

internal sealed class RuleConfigurationDialog : ContentDialog
{
    public ScoringRuleViewModel Editor { get; }

    public RuleConfigurationDialog(ScoringRuleViewModel rule)
    {
        Editor = rule.CreateDraft();
        Title = $"{rule.Name} scoring";
        PrimaryButtonText = "Save";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;

        var panel = new StackPanel { Spacing = 12, MinWidth = 300 };
        panel.Children.Add(CreateNumberBox("Weight", nameof(Editor.Weight), "RuleWeightInput", 0, 100));
        if (Editor.IsDirectional)
        {
            panel.Children.Add(CreateNumberBox("Processing mean X bias (-1 to 1)", nameof(Editor.XBias), "RuleXBiasInput", -1, 1));
            panel.Children.Add(CreateNumberBox("Mean Y bias (-1 to 1)", nameof(Editor.YBias), "RuleYBiasInput", -1, 1));
            panel.Children.Add(new TextBlock
            {
                Text = "Each growing cell samples a fixed bias uniformly around each mean, with spread 1 - abs(mean). Outputs always use X = 0. Biases select targets, not individual growth steps.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 340
            });
        }
        var validation = new InfoBar { Severity = InfoBarSeverity.Error, IsClosable = false, Title = "Invalid settings" };
        validation.SetBinding(InfoBar.IsOpenProperty, Bind(nameof(Editor.HasValidationError)));
        validation.SetBinding(InfoBar.MessageProperty, Bind(nameof(Editor.ValidationMessage)));
        AutomationProperties.SetAutomationId(validation, "RuleValidationInfo");
        panel.Children.Add(validation);
        panel.Children.Add(new TextBlock
        {
            Text = "Changes apply to the next simulation. Cancel leaves the rule unchanged.",
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 340
        });
        Content = panel;
        PrimaryButtonClick += OnPrimaryButtonClick;
    }

    private NumberBox CreateNumberBox(string header, string property, string id, double minimum, double maximum)
    {
        var box = new NumberBox
        {
            Header = header,
            Minimum = minimum,
            Maximum = maximum,
            SmallChange = 0.1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
        };
        box.SetBinding(NumberBox.ValueProperty, Bind(property, BindingMode.TwoWay));
        AutomationProperties.SetAutomationId(box, id);
        return box;
    }

    private Binding Bind(string property, BindingMode mode = BindingMode.OneWay) => new()
    {
        Source = Editor,
        Path = new PropertyPath(property),
        Mode = mode
    };

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = !Editor.Validate();
    }
}
