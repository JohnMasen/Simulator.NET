using System.ComponentModel;
using System.Numerics;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using NuralGridTest.WinUI.Rendering;
using NuralGridTest.WinUI.ViewModels;
using Windows.Graphics;

namespace NuralGridTest.WinUI;

public sealed partial class SignalSimulationWindow : Window
{
    private readonly DispatcherTimer timer = new();
    public SignalSimulationViewModel ViewModel { get; }

    public SignalSimulationWindow(SimulationResultViewModel result)
    {
        ViewModel = new SignalSimulationViewModel(result);
        InitializeComponent();
        Title = $"NuralGridTest - {result.Name} Signal Simulation";
        AppWindow.Resize(new SizeInt32(1500, 960));
        timer.Tick += Timer_Tick;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Closed += SignalSimulationWindow_Closed;
    }

    private void Timer_Tick(object? sender, object e) => ViewModel.Tick();

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SignalSimulationViewModel.RenderVersion)) SignalCanvas.Invalidate();
        if (e.PropertyName is nameof(SignalSimulationViewModel.IsRunning) or nameof(SignalSimulationViewModel.StepsPerSecond))
        {
            timer.Interval = TimeSpan.FromSeconds(1 / ViewModel.StepsPerSecond);
            if (ViewModel.IsRunning) timer.Start();
            else timer.Stop();
        }
    }

    private void SignalCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var style = new SignalDiagramStyle((float)(ViewModel.NodeBaseBrightnessPercent / 100),
            (float)ViewModel.ConnectionWidth, (float)ViewModel.PointRadius, ViewModel.BoostWeakSignals,
            ViewModel.UseNodeHighlights, (int)ViewModel.NodeHighlightFadeFrames);
        SimulationRenderer.DrawSignal(args.DrawingSession, CanvasSize(), ViewModel.Simulation, ViewModel.Signals,
            ViewModel.SelectedCell?.Id, ViewModel.UseGridLayout, style);
    }

    private void SignalCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(SignalCanvas).Position;
        int? id = SimulationRenderer.HitTestLogic(new Vector2((float)point.X, (float)point.Y), CanvasSize(),
            ViewModel.Simulation, ViewModel.UseGridLayout, (float)ViewModel.PointRadius);
        ViewModel.SelectedCell = id.HasValue ? ViewModel.Cells.Single(cell => cell.Id == id.Value) : null;
    }

    private Vector2 CanvasSize() => new((float)SignalCanvas.ActualWidth, (float)SignalCanvas.ActualHeight);

    private void SignalSimulationWindow_Closed(object sender, WindowEventArgs args)
    {
        ViewModel.Pause();
        timer.Stop();
        timer.Tick -= Timer_Tick;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        SignalCanvas.RemoveFromVisualTree();
    }
}
