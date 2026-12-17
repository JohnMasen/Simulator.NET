using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using NuralGridTest.WinUI.Simulation;
using NuralGridTest.WinUI.ViewModels;
using NuralGridTest.WinUI.Views;
using Windows.Graphics;
using Windows.Storage.Pickers;

namespace NuralGridTest.WinUI;

public sealed partial class MainWindow : Window
{
    private readonly Dictionary<SimulationRecording, ReplayWindow> replayWindows = [];
    private readonly Dictionary<SimulationRecording, SignalSimulationWindow> signalWindows = [];
    public MainViewModel ViewModel { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.Resize(new SizeInt32(1500, 960));
        Closed += MainWindow_Closed;
    }

    private void Result_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        OpenResult(sender);
        e.Handled = true;
    }

    private void Replay_Click(object sender, RoutedEventArgs e) => OpenResult(sender);

    private async void SaveGrid_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SimulationResultViewModel result })
            throw new InvalidOperationException("Saving a grid requires a completed simulation result.");
        if (!ViewModel.CanConfigure)
        {
            ViewModel.ReportGridFileError("Wait for the current operation to finish before saving a grid.");
            return;
        }
        try
        {
            var picker = new FileSavePicker { SuggestedFileName = $"Grid-{result.Name.Replace('#', '-')}" };
            picker.FileTypeChoices.Add("Cell grid", new List<string> { ".cgrid" });
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            if (await picker.PickSaveFileAsync() is { } file) await ViewModel.SaveGridAsync(result, file.Path);
        }
        catch (COMException exception)
        {
            ViewModel.ReportGridFileError($"Could not open the save dialog: {exception.Message}");
        }
    }

    private async void LoadGrid_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".cgrid");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            if (await picker.PickSingleFileAsync() is { } file) await ViewModel.LoadGridAsync(file.Path);
        }
        catch (COMException exception)
        {
            ViewModel.ReportGridFileError($"Could not open the load dialog: {exception.Message}");
        }
    }

    private void Signal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SimulationResultViewModel result })
            throw new InvalidOperationException("Signal simulation must be opened from a completed result.");
        OpenSignalSimulation(result);
    }

    private void OpenSignalSimulation(SimulationResultViewModel result)
    {
        if (!signalWindows.TryGetValue(result.Recording, out var window))
        {
            window = new SignalSimulationWindow(result);
            signalWindows.Add(result.Recording, window);
            window.Closed += (_, _) => signalWindows.Remove(result.Recording);
        }
        window.Activate();
    }

    private async void ModifyWeightMatrix_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new WeightMatrixDialog(ViewModel.InitialWeights) { XamlRoot = Root.XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.ApplyWeightMatrix(dialog.Matrix ?? throw new InvalidOperationException("The weight matrix was not saved."));
        }
    }

    private void OpenResult(object sender)
    {
        if (sender is not FrameworkElement { DataContext: SimulationResultViewModel result })
        {
            throw new InvalidOperationException("Replay must be opened from a completed simulation result.");
        }
        if (!replayWindows.TryGetValue(result.Recording, out var window))
        {
            window = new ReplayWindow(result, () => OpenSignalSimulation(result));
            replayWindows.Add(result.Recording, window);
            window.Closed += (_, _) => replayWindows.Remove(result.Recording);
        }
        window.Activate();
    }

    private async void ConfigureRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ScoringRuleViewModel rule })
        {
            throw new InvalidOperationException("The configuration button must belong to a scoring rule.");
        }
        var dialog = new RuleConfigurationDialog(rule) { XamlRoot = Root.XamlRoot };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            rule.ApplyConfiguration(dialog.Editor);
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        ViewModel.RunSimulationCommand.Cancel();
        foreach (var window in replayWindows.Values.ToArray())
        {
            window.Close();
        }
        foreach (var window in signalWindows.Values.ToArray())
        {
            window.Close();
        }
    }
}
