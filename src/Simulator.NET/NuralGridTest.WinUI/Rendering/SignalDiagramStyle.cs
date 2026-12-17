using Windows.UI;

namespace NuralGridTest.WinUI.Rendering;

internal readonly record struct SignalDiagramStyle(float NodeBaseBrightness, float ConnectionWidth, float PointRadius,
    bool BoostWeakSignals, bool UseNodeHighlights, int NodeHighlightFadeFrames)
{
    public float GetSignalBrightness(float energy) => BoostWeakSignals ? MathF.Sqrt(energy) : energy;
    public float GetNodeBrightness(float energy) => NodeBaseBrightness + (1 - NodeBaseBrightness)
        * (UseNodeHighlights ? energy : GetSignalBrightness(energy));

    public static Color WithBrightness(Color color, float brightness)
        => Color.FromArgb(255, Scale(color.R, brightness), Scale(color.G, brightness), Scale(color.B, brightness));

    private static byte Scale(byte component, float brightness)
    {
        float srgb = component / 255f;
        float linear = (srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f)) * brightness;
        float result = linear <= 0.0031308f ? linear * 12.92f : 1.055f * MathF.Pow(linear, 1 / 2.4f) - 0.055f;
        return (byte)Math.Clamp(MathF.Round(result * 255), 0, 255);
    }
}
