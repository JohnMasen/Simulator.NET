using Point = System.Drawing.Point;
using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI;
using NuralGridTest.Core;
using NuralGridTest.WinUI.Simulation;
using Windows.UI;

namespace NuralGridTest.WinUI.Rendering;

internal readonly record struct GridDiagramStyle(bool UseCellColors, Color Color, float Opacity, float PointRadius, bool ShowConnections);

internal static class SimulationRenderer
{
    private static readonly Color SingleColor = Color.FromArgb(255, 56, 189, 248);
    private static readonly Color SignalColor = Color.FromArgb(255, 255, 232, 64);

    public static void DrawGrid(CanvasDrawingSession drawing, Vector2 size, SimulationReplay simulation, int? selectedId, bool focusSelected, bool useCellColors)
    {
        if (size.X < 60 || size.Y < 60)
        {
            return;
        }
        var grid = simulation.Grid;
        var layout = GridLayout.Create(size, grid.Width, grid.Height);
        DrawGridLines(drawing, layout, grid.Width, grid.Height);
        float pointSize = Math.Clamp(layout.Spacing * 0.6f, 2f, 9f) / 2f;
        foreach (var cell in simulation.Cells.OrderBy(item => item.ID == selectedId ? 1 : 0))
        {
            if (focusSelected && selectedId.HasValue && cell.ID != selectedId)
            {
                continue;
            }
            var growth = simulation.Growths[cell.ID];
            var color = WithAlpha(useCellColors ? CellColor(cell.ID) : SingleColor, cell.ID == selectedId ? (byte)240 : (byte)140);
            foreach (var point in growth.ConnectorPoints)
            {
                var position = layout.Position(point);
                drawing.FillRectangle(position.X - pointSize / 2, position.Y - pointSize / 2, pointSize, pointSize, color);
            }
            if (growth.Status == GrowthStatusEnum.Growing && growth.ConnectorPoints.Count > 0)
            {
                drawing.FillCircle(layout.Position(growth.ConnectorPoints[^1]), Math.Max(1.5f, pointSize / 3), Colors.White);
            }
        }
        using var format = CreateTextFormat(11);
        float nodeRadius = Math.Clamp(layout.Spacing * 0.32f, 3f, 8f);
        foreach (var cell in simulation.Cells)
        {
            var position = layout.Position(cell.Position);
            var color = useCellColors ? CellColor(cell.ID) : SingleColor;
            DrawNode(drawing, position, nodeRadius, simulation.Profiles[cell.ID].Role, color,
                cell.ID == selectedId ? Colors.White : Colors.Black, cell.ID == selectedId ? 2f : 1f);
            if (layout.Spacing >= 13 || cell.ID == selectedId)
            {
                drawing.DrawText(cell.ID.ToString(), position - new Vector2(0, nodeRadius + 9), Colors.White, format);
            }
        }
    }

    public static void DrawLogic(CanvasDrawingSession drawing, Vector2 size, SimulationReplay simulation, int? selectedId, bool focusSelected, bool useGridLayout, GridDiagramStyle gridStyle)
    {
        if (simulation.Cells.Count == 0 || size.X < 60 || size.Y < 60)
        {
            return;
        }
        var grid = simulation.Grid;
        var gridLayout = GridLayout.Create(size, grid.Width, grid.Height);
        if (useGridLayout)
        {
            DrawGridLines(drawing, gridLayout, grid.Width, grid.Height);
        }
        float nodeRadius = gridStyle.PointRadius;
        var positions = LogicPositions(size, simulation, useGridLayout);
        using var dashedStyle = new CanvasStrokeStyle { DashStyle = CanvasDashStyle.Dash };
        using var weightFormat = CreateTextFormat(11);
        float opacity = useGridLayout && !gridStyle.UseCellColors ? gridStyle.Opacity : 1f;
        foreach (var receiver in simulation.Cells.Where(_ => !useGridLayout || gridStyle.ShowConnections))
        {
            if (receiver.InputWeights.Count != receiver.Inputs.Count)
            {
                throw new InvalidOperationException("Each connection must have exactly one weight.");
            }
            for (int port = 0; port < receiver.Inputs.Count; port++)
            {
                int inputId = receiver.Inputs[port];
                bool related = selectedId is null || receiver.ID == selectedId || inputId == selectedId;
                if (focusSelected && !related)
                {
                    continue;
                }
                bool reciprocal = simulation.Cells[inputId - 1].Inputs.Contains(receiver.ID);
                DrawArrow(drawing, positions[inputId], positions[receiver.ID],
                    WithAlpha(LogicColor(receiver.ID, useGridLayout, gridStyle), (byte)MathF.Round((related ? 235 : 85) * opacity)),
                    related ? 1.8f : 1f, reciprocal ? Math.Min(4f, nodeRadius / 2) : 0f, null, nodeRadius);
                if (selectedId.HasValue && related)
                {
                    DrawWeightLabel(drawing, size, positions[inputId], positions[receiver.ID], receiver.InputWeights[port],
                        reciprocal ? Math.Min(4f, nodeRadius / 2) : 0f, opacity, weightFormat);
                }
            }
            var growth = simulation.Growths[receiver.ID];
            if (growth.Status == GrowthStatusEnum.Growing)
            {
                bool related = selectedId is null || receiver.ID == selectedId || growth.NextCell == selectedId;
                if (!focusSelected || related)
                {
                    DrawArrow(drawing, positions[growth.NextCell], positions[receiver.ID],
                        WithAlpha(LogicColor(receiver.ID, useGridLayout, gridStyle), (byte)MathF.Round((related ? 175 : 60) * opacity)), 1f, 0f, dashedStyle, nodeRadius);
                }
            }
        }
        using var format = CreateTextFormat(11);
        foreach (var cell in simulation.Cells)
        {
            var position = positions[cell.ID];
            DrawNode(drawing, position, nodeRadius, simulation.Profiles[cell.ID].Role,
                WithAlpha(LogicColor(cell.ID, useGridLayout, gridStyle), (byte)MathF.Round(255 * opacity)),
                WithAlpha(cell.ID == selectedId ? Colors.White : Colors.Black,
                    cell.ID == selectedId ? (byte)255 : (byte)MathF.Round(255 * opacity)), cell.ID == selectedId ? 2.5f : 1f);
            if (!useGridLayout || gridLayout.Spacing >= 13 || cell.ID == selectedId)
            {
                var labelPosition = position - new Vector2(0, nodeRadius + 9);
                drawing.DrawText(cell.ID.ToString(), labelPosition,
                    WithAlpha(Colors.White, (byte)MathF.Round(255 * opacity)), format);
            }
        }
    }

    public static void DrawSignal(CanvasDrawingSession drawing, Vector2 size, SimulationReplay simulation,
        InputSignalSimulation signals, int? selectedId, bool useGridLayout, SignalDiagramStyle style)
    {
        if (simulation.Cells.Count == 0 || size.X < 60 || size.Y < 60) return;
        var positions = LogicPositions(size, simulation, useGridLayout);
        if (!style.UseNodeHighlights)
        {
            foreach (var connection in signals.EverEnergizedConnections)
            {
                bool reciprocal = simulation.Cells[connection.SourceId - 1].Inputs.Contains(connection.ReceiverId);
                float brightness = signals.GetConnectionBrightness(connection.SourceId, connection.ReceiverId, connection.Port);
                DrawSignalConnection(drawing, positions[connection.SourceId], positions[connection.ReceiverId], style.GetSignalBrightness(brightness),
                    reciprocal ? Math.Min(4f, style.PointRadius / 2) : 0, style.PointRadius, style.ConnectionWidth);
            }
        }
        using var format = CreateTextFormat(11);
        foreach (var cell in simulation.Cells)
        {
            float brightness = style.GetNodeBrightness(style.UseNodeHighlights
                ? signals.GetNodeHighlightBrightness(cell.ID, style.NodeHighlightFadeFrames)
                : signals.GetNodeDisplayBrightness(cell.ID));
            var position = positions[cell.ID];
            DrawNode(drawing, position, style.PointRadius, simulation.Profiles[cell.ID].Role,
                SignalDiagramStyle.WithBrightness(SignalColor, brightness),
                SignalDiagramStyle.WithBrightness(cell.ID == selectedId ? Colors.White : SignalColor, brightness),
                cell.ID == selectedId ? 2f : 1f);
            drawing.DrawText(cell.ID.ToString(), position - new Vector2(0, style.PointRadius + 10),
                SignalDiagramStyle.WithBrightness(Colors.White, brightness), format);
        }
    }

    public static int? HitTestGrid(Vector2 pointer, Vector2 size, SimulationReplay simulation)
    {
        var layout = GridLayout.Create(size, simulation.Grid.Width, simulation.Grid.Height);
        return HitTest(pointer, simulation.Cells.Select(cell => (cell.ID, layout.Position(cell.Position))));
    }

    public static int? HitTestLogic(Vector2 pointer, Vector2 size, SimulationReplay simulation, bool useGridLayout, float pointRadius)
    {
        return HitTest(pointer, LogicPositions(size, simulation, useGridLayout).Select(item => (item.Key, item.Value)),
            Math.Max(4, pointRadius * MathF.Sqrt(2) + 3));
    }

    private static Dictionary<int, Vector2> LogicPositions(Vector2 size, SimulationReplay simulation, bool useGridLayout)
    {
        var layout = GridLayout.Create(size, simulation.Grid.Width, simulation.Grid.Height);
        return simulation.Cells.Select((cell, index) => (cell.ID, Position: useGridLayout
            ? layout.Position(cell.Position) : LogicPosition(index, simulation.Cells.Count, size)))
            .ToDictionary(item => item.ID, item => item.Position);
    }

    private static void DrawGridLines(CanvasDrawingSession drawing, GridLayout layout, int columns, int rows)
    {
        var color = Color.FromArgb(255, 44, 55, 75);
        for (int column = 0; column < columns; column++)
        {
            drawing.DrawLine(layout.Position(new Point(column, 0)), layout.Position(new Point(column, rows - 1)), color);
        }
        for (int row = 0; row < rows; row++)
        {
            drawing.DrawLine(layout.Position(new Point(0, row)), layout.Position(new Point(columns - 1, row)), color);
        }
    }

    private static int? HitTest(Vector2 pointer, IEnumerable<(int Id, Vector2 Position)> candidates, float radius = 16f)
    {
        int? closest = null;
        float closestDistance = radius * radius;
        foreach (var candidate in candidates)
        {
            float distance = Vector2.DistanceSquared(pointer, candidate.Position);
            if (distance <= closestDistance)
            {
                closest = candidate.Id;
                closestDistance = distance;
            }
        }
        return closest;
    }

    private static Vector2 LogicPosition(int index, int count, Vector2 size)
    {
        var center = size / 2;
        if (count == 1)
        {
            return center;
        }
        float angle = -MathF.PI / 2 + 2 * MathF.PI * index / count;
        float radius = Math.Max(1, Math.Min(size.X, size.Y) / 2 - 30);
        return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
    }

    private static void DrawArrow(CanvasDrawingSession drawing, Vector2 from, Vector2 to, Color color, float width, float offset, CanvasStrokeStyle? style, float nodeRadius)
    {
        var delta = to - from;
        if (delta.LengthSquared() < 1)
        {
            return;
        }
        var direction = Vector2.Normalize(delta);
        var normal = new Vector2(-direction.Y, direction.X);
        float padding = Math.Min(nodeRadius + 2, delta.Length() * 0.3f);
        var start = from + direction * padding + normal * offset;
        var end = to - direction * padding + normal * offset;
        float headSize = Math.Min(7, Vector2.Distance(start, end) * 0.45f);
        drawing.DrawLine(start, end, color, width, style);
        drawing.DrawLine(end, end - direction * headSize + normal * headSize / 2, color, width);
        drawing.DrawLine(end, end - direction * headSize - normal * headSize / 2, color, width);
    }

    private static void DrawWeightLabel(CanvasDrawingSession drawing, Vector2 size, Vector2 from, Vector2 to,
        float weight, float offset, float opacity, CanvasTextFormat format)
    {
        var delta = to - from;
        if (delta.LengthSquared() < 1) return;
        var normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X));
        var position = (from + to) / 2 + normal * (offset + 12);
        string text = $"w={weight:G6}";
        float width = Math.Min(size.X - 4, text.Length * 7f + 12);
        position.X = Math.Clamp(position.X, width / 2 + 2, size.X - width / 2 - 2);
        position.Y = Math.Clamp(position.Y, 12, size.Y - 12);
        drawing.FillRoundedRectangle(position.X - width / 2, position.Y - 10, width, 20, 3, 3,
            WithAlpha(Color.FromArgb(255, 17, 24, 39), (byte)MathF.Round(230 * opacity)));
        drawing.DrawText(text, position, WithAlpha(Colors.White, (byte)MathF.Round(255 * opacity)), format);
    }

    private static void DrawSignalConnection(CanvasDrawingSession drawing, Vector2 from, Vector2 to, float brightness, float offset, float nodeRadius, float width)
    {
        if (Vector2.DistanceSquared(from, to) < 1) return;
        if (brightness > 0)
        {
            var color = SignalDiagramStyle.WithBrightness(SignalColor, brightness);
            DrawArrow(drawing, from, to, color, width, offset, null, nodeRadius);
            var direction = Vector2.Normalize(to - from);
            var normal = new Vector2(-direction.Y, direction.X);
            float padding = Math.Min(nodeRadius + 2, Vector2.Distance(from, to) * 0.3f);
            drawing.FillCircle(to - direction * padding + normal * offset, Math.Max(1.5f, width / 2), color);
        }
        DrawArrow(drawing, from, to, Colors.White, 1f, offset, null, nodeRadius);
    }

    private static void DrawNode(CanvasDrawingSession drawing, Vector2 position, float radius, CellRole role,
        Color fill, Color outline, float outlineWidth)
    {
        switch (role)
        {
            case CellRole.Input:
                drawing.FillRectangle(position.X - radius, position.Y - radius, radius * 2, radius * 2, fill);
                drawing.DrawRectangle(position.X - radius - 1, position.Y - radius - 1,
                    (radius + 1) * 2, (radius + 1) * 2, outline, outlineWidth);
                break;
            case CellRole.Processing:
                drawing.FillCircle(position, radius, fill);
                drawing.DrawCircle(position, radius + 1, outline, outlineWidth);
                break;
            case CellRole.Output:
                using (var triangle = CanvasGeometry.CreatePolygon(drawing,
                    [position + new Vector2(0, -radius), position + new Vector2(radius, radius), position + new Vector2(-radius, radius)]))
                {
                    drawing.FillGeometry(triangle, fill);
                    drawing.DrawGeometry(triangle, outline, outlineWidth);
                }
                break;
            default:
                throw new InvalidOperationException("Unknown cell role.");
        }
    }

    private static Color LogicColor(int id, bool useGridLayout, GridDiagramStyle gridStyle)
        => useGridLayout && !gridStyle.UseCellColors ? gridStyle.Color : CellColor(id);

    private static Color CellColor(int id)
    {
        double hue = ((0.55 + (id - 1) * 0.618033988749895) % 1) * 6;
        byte rising = (byte)(80 + 160 * (hue % 1));
        byte falling = (byte)(240 - 160 * (hue % 1));
        return (int)hue switch
        {
            0 => Color.FromArgb(255, 240, rising, 80),
            1 => Color.FromArgb(255, falling, 240, 80),
            2 => Color.FromArgb(255, 80, 240, rising),
            3 => Color.FromArgb(255, 80, falling, 240),
            4 => Color.FromArgb(255, rising, 80, 240),
            _ => Color.FromArgb(255, 240, 80, falling)
        };
    }
    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
    private static CanvasTextFormat CreateTextFormat(float size) => new()
    {
        FontSize = size,
        HorizontalAlignment = CanvasHorizontalAlignment.Center,
        VerticalAlignment = CanvasVerticalAlignment.Center
    };

    private readonly record struct GridLayout(Vector2 Offset, float Spacing, int Rows)
    {
        public static GridLayout Create(Vector2 size, int columns, int rows)
        {
            float spacing = Math.Min(Math.Max(1, size.X - 48) / (columns - 1), Math.Max(1, size.Y - 48) / (rows - 1));
            return new GridLayout((size - new Vector2(columns - 1, rows - 1) * spacing) / 2, spacing, rows);
        }

        public Vector2 Position(Point point) => Offset + new Vector2(point.X, Rows - 1 - point.Y) * Spacing;
    }
}
