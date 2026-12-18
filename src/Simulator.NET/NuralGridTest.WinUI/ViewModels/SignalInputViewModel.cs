using CommunityToolkit.Mvvm.ComponentModel;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class SignalInputViewModel(int cellId, bool isSelected, int outgoingConnectionCount) : ObservableObject
{
    private bool isSelected = isSelected;
    private double value = 1;
    private float brightness;

    public int CellId { get; } = cellId;
    public int OutgoingConnectionCount { get; } = outgoingConnectionCount;
    public string Label => $"Input #{CellId}";
    public string ToggleAutomationId => $"SignalInputEnabled_{CellId}";
    public string ValueAutomationId => $"SignalInputValue_{CellId}";
    public string BrightnessAutomationId => $"SignalInputBrightness_{CellId}";
    public bool IsSelected { get => isSelected; set => SetProperty(ref isSelected, value); }
    public double Value { get => value; set => SetProperty(ref this.value, value); }
    public string BrightnessText => $"Outgoing connections {OutgoingConnectionCount}\nDisplay intensity {brightness:P4}";

    public void Refresh(float value)
    {
        if (SetProperty(ref brightness, value)) OnPropertyChanged(nameof(BrightnessText));
    }
}
