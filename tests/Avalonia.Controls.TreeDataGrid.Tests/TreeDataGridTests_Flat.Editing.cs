using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;

namespace Avalonia.Controls.TreeDataGridTests
{
    public partial class TreeDataGridTests_Flat
    {
        public class Editing
        {
            [AvaloniaFact(Timeout = 10000)]
            public void A_Template_Cell_Without_Gestures_Begins_And_Cancels_An_Edit_From_Code()
            {
                var (target, _) = CreateTarget(columns: new IColumn<Model>[]
                {
                    new TemplateColumn<Model>(
                        "Title",
                        new FuncDataTemplate<Model>((_, _) => new TextBlock()),
                        new FuncDataTemplate<Model>((_, _) => new TextBox()),
                        options: new TemplateColumnOptions<Model> { BeginEditGestures = BeginEditGestures.None }),
                });
                var window = TopLevel.GetTopLevel(target)!;
                var cell = Assert.IsType<TreeDataGridTemplateCell>(target.TryGetCell(0, 1));
                Assert.True(cell.Model!.CanEdit);

                // No gesture: F2 on the focused cell does not begin an edit.
                cell.Focus();
                PressKey(window, Key.F2);
                Assert.False(cell.IsEditing);

                // From code.
                cell.BeginEdit();
                Assert.True(cell.IsEditing);
                Assert.Contains(":editing", cell.Classes);
                cell.CancelEdit();
                Assert.False(cell.IsEditing);
                Assert.DoesNotContain(":editing", cell.Classes);

                cell.BeginEdit();
                cell.EndEdit();
                Assert.False(cell.IsEditing);
                Dispatcher.UIThread.RunJobs();
            }
        }
    }
}
