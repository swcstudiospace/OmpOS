using Autonogrammer.Contracts.Ui;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Autonogrammer.Native.Views.Blocks;

/// <summary>
/// A plan panel: its steps as a checklist — the status glyph, the step text and the status in words —
/// the same rows the Planner panel pins above the composer, so the card in the transcript and the
/// pinned panel never disagree.
/// </summary>
internal partial class PlanBlockView : UserControl
{
    /// <summary>Builds the panel for one plan.</summary>
    /// <param name="block">The plan block.</param>
    /// <exception cref="ArgumentNullException"><paramref name="block"/> is null.</exception>
    public PlanBlockView(PlanBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);

        InitializeComponent();
        foreach (var row in PlannerProjection.RowsOf(block))
        {
            Steps.Children.Add(StepRow(row));
        }
    }

    private static Grid StepRow(PlannerStepRow row)
    {
        var icon = new StageIcon
        {
            IconKey = row.IconKey,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Grid.SetColumn(icon, 0);

        var text = BlockControls.Text(row.Text, "plan-step");
        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 1);

        var status = BlockControls.Text(row.StatusText, "plan-step-status");
        status.Classes.Add("muted");
        status.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(status, 2);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = BlockTokens.Get<double>("Autonogrammer.Gap.Sm"),
        };
        grid.Children.Add(icon);
        grid.Children.Add(text);
        grid.Children.Add(status);
        return grid;
    }
}
