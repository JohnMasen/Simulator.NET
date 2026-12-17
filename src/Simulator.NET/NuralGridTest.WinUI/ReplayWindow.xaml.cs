using System.ComponentModel;
using System.Numerics;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using NuralGridTest.WinUI.Rendering;
using NuralGridTest.WinUI.ViewModels;
using Windows.Graphics;

namespace NuralGridTest.WinUI;

public sealed partial class ReplayWindow : Window
{
    private readonly DispatcherTimer timer = new();
    private readonly Action openSignalSimulation;
    public ReplayViewModel ViewModel { get; }

    public ReplayWindow(SimulationResultViewModel result, Action openSignalSimulation)
    {
        ArgumentNullException.ThrowIfNull(openSignalSimulation);
        this.openSignalSimulation = openSignalSimulation;
        ViewModel = new ReplayViewModel(result);
        InitializeComponent();
        Title = $"NuralGridTest - {result.Name} Replay";
        AppWindow.Resize(new SizeInt32(1500, 960));
        timer.Tick += Timer_Tick;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Closed += ReplayWindow_Closed;
    }

    private void Timer_Tick(object? sender, object e) => ViewModel.Tick();

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReplayViewModel.RenderVersion))
        {
            DiagramCanvas.Invalidate();
        }
        if (e.PropertyName is nameof(ReplayViewModel.IsRunning) or nameof(ReplayViewModel.StepsPerSecond))
        {
            timer.Interval = TimeSpan.FromSeconds(1 / ViewModel.StepsPerSecond);
            if (ViewModel.IsRunning) timer.Start();
            else timer.Stop();
        }
    }

    private void DiagramCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        if (ViewModel.IsPhysicalDiagram)
        {
            SimulationRenderer.DrawGrid(args.DrawingSession, CanvasSize(sender), ViewModel.Simulation,
                ViewModel.SelectedCell?.Id, ViewModel.FocusSelected, ViewModel.PhysicalUseCellColors);
        }
        else
        {
            var style = new GridDiagramStyle(ViewModel.GridUseCellColors, ViewModel.GridColor,
                (float)ViewModel.GridOpacity, (float)ViewModel.GridPointRadius, ViewModel.GridShowConnections);
            SimulationRenderer.DrawLogic(args.DrawingSession, CanvasSize(sender), ViewModel.Simulation,
                ViewModel.SelectedCell?.Id, ViewModel.FocusSelected, ViewModel.IsGridDiagram, style);
        }
    }

    private void DiagramCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(DiagramCanvas).Position;
        var pointer = new Vector2((float)point.X, (float)point.Y);
        SelectCell(ViewModel.IsPhysicalDiagram
            ? SimulationRenderer.HitTestGrid(pointer, CanvasSize(DiagramCanvas), ViewModel.Simulation)
            : SimulationRenderer.HitTestLogic(pointer, CanvasSize(DiagramCanvas), ViewModel.Simulation,
                ViewModel.IsGridDiagram, (float)ViewModel.GridPointRadius));
    }

    private void SelectCell(int? id)
    {
        ViewModel.SelectedCell = id.HasValue ? ViewModel.Cells.Single(cell => cell.Id == id.Value) : null;
    }

    private static Vector2 CanvasSize(CanvasControl canvas) => new((float)canvas.ActualWidth, (float)canvas.ActualHeight);

    private void SignalSimulation_Click(object sender, RoutedEventArgs e) => openSignalSimulation();

    private void ReplayWindow_Closed(object sender, WindowEventArgs args)
    {
        ViewModel.Pause();
        timer.Stop();
        timer.Tick -= Timer_Tick;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        DiagramCanvas.RemoveFromVisualTree();
    }
}
