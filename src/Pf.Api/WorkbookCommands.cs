using Pf.Core;
using Pf.Data;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    private sealed class AttachWorkbookCommand(Folder folder, Workbook workbook, string description = "Add result workbook", string script = "PublishAnalysisData()") : ICommand
    {
        public string Description => description;
        public void Do() => folder.AddItem(workbook);
        public void Undo() => folder.RemoveItem(workbook);
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => script;
    }
}
