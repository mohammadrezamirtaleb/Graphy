using Pf.Plot;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    /// <summary>Links axes using persistable expressions in x through the undo and audit stream.</summary>
    public void LinkAxesByExpression(Axis slaveAxis, Axis masterAxis, string forward, string? inverse = null)
    {
        ArgumentNullException.ThrowIfNull(slaveAxis);
        ArgumentNullException.ThrowIfNull(masterAxis);
        if (ReferenceEquals(slaveAxis, masterAxis)) throw new ArgumentException("An axis cannot link to itself.", nameof(masterAxis));
        var link = new ExpressionAxisLinkage(masterAxis, forward, inverse);
        _ = link.ForwardTransform!(masterAxis.Scale.Min);
        _ = link.ForwardTransform!(masterAxis.Scale.Max);
        var command = new LinkAxesCommand(slaveAxis, link);
        Commands.Execute(command);
        Audit.Append(Environment.UserName, "LinkAxesByExpression", command.ToScript(), "");
    }
}
