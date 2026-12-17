using CommunityToolkit.Mvvm.ComponentModel;

namespace NuralGridTest.WinUI.ViewModels;

public enum ScoringRuleKind
{
    Direction,
    Distance
}

public sealed class ScoringRuleViewModel(ScoringRuleKind kind) : ObservableObject
{
    private bool isEnabled = true;
    private double weight = 1;
    private double xBias = kind == ScoringRuleKind.Direction ? 0.6 : 0;
    private double yBias;
    private string validationMessage = string.Empty;

    public ScoringRuleKind Kind { get; } = kind;
    public string Name => Kind switch
    {
        ScoringRuleKind.Direction => "Direction",
        ScoringRuleKind.Distance => "Distance",
        _ => throw new InvalidOperationException("Unknown scoring rule kind.")
    };
    public bool IsDirectional => Kind == ScoringRuleKind.Direction;
    public string ToggleAutomationId => $"{Kind}RuleEnabled";
    public string ConfigureAutomationId => $"{Kind}RuleConfigure";
    public string ConfigureLabel => $"Configure {Name}";
    public bool IsEnabled { get => isEnabled; set => SetProperty(ref isEnabled, value); }
    public double Weight
    {
        get => weight;
        set
        {
            if (SetProperty(ref weight, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }
    public double XBias
    {
        get => xBias;
        set
        {
            if (SetProperty(ref xBias, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }
    public double YBias
    {
        get => yBias;
        set
        {
            if (SetProperty(ref yBias, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }
    public string Summary => IsDirectional
        ? $"Weight {Weight:G3}; mean X {XBias:G3}; mean Y {YBias:G3}"
        : $"Weight {Weight:G3}; nearer scores higher";
    public string ValidationMessage
    {
        get => validationMessage;
        private set
        {
            if (SetProperty(ref validationMessage, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
            }
        }
    }
    public bool HasValidationError => !string.IsNullOrEmpty(ValidationMessage);

    public ScoringRuleViewModel CreateDraft() => new(Kind)
    {
        IsEnabled = IsEnabled,
        Weight = Weight,
        XBias = XBias,
        YBias = YBias
    };

    public void ApplyConfiguration(ScoringRuleViewModel draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (draft.Kind != Kind || !draft.Validate())
        {
            throw new ArgumentException("The scoring rule configuration is invalid.", nameof(draft));
        }
        Weight = draft.Weight;
        XBias = draft.XBias;
        YBias = draft.YBias;
    }

    public bool Validate()
    {
        ValidationMessage = string.Empty;
        if (!double.IsFinite(Weight) || Weight < 0 || Weight > 100)
        {
            ValidationMessage = "Weight must be a finite number between 0 and 100.";
        }
        else if (IsDirectional && (!double.IsFinite(XBias) || XBias < -1 || XBias > 1
            || !double.IsFinite(YBias) || YBias < -1 || YBias > 1))
        {
            ValidationMessage = "Both direction biases must be finite numbers between -1 and 1.";
        }
        return !HasValidationError;
    }
}
