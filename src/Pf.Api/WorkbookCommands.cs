using Pf.Core;
using Pf.Data;

namespace Pf.Api;

public sealed partial class PlotforgeSession
{
    private sealed class AttachWorkbookCommand(Folder folder, Workbook workbook) : ICommand
    {
        public string Description => "Add result workbook";
        public void Do() => folder.AddItem(workbook);
        public void Undo() => folder.RemoveItem(workbook);
        public bool TryMerge(ICommand nextCommand) => false;
        public string ToScript() => "PublishAnalysisData()";
    }
}
