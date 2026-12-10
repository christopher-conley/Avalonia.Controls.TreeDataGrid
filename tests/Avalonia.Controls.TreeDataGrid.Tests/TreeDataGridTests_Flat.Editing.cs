using System.Linq;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

            [AvaloniaFact(Timeout = 10000)]
            public void Keys_From_An_Editing_Cells_Editor_Leave_The_Selection_Alone()
            {
                var (target, _) = CreateTarget(columns: new IColumn<Model>[]
                {
                    new TemplateColumn<Model>(
                        "Title",
                        new FuncDataTemplate<Model>((_, _) => new TextBlock()),
                        new FuncDataTemplate<Model>((_, _) => new Border { Focusable = true }),
                        options: new TemplateColumnOptions<Model> { BeginEditGestures = BeginEditGestures.None }),
                });
                var window = TopLevel.GetTopLevel(target)!;

                // The editing template shown all the time (the theme swaps it in for :editing).
                window.Styles.Add(new Style(x => x.OfType<TreeDataGridTemplateCell>())
                {
                    Setters =
                    {
                        new Setter(TemplatedControl.TemplateProperty, new FuncControlTemplate<TreeDataGridTemplateCell>((x, _) =>
                            new ContentPresenter
                            {
                                Name = "PART_ContentPresenter",
                                [~ContentPresenter.ContentProperty] = x[~TreeDataGridTemplateCell.ContentProperty],
                                [~ContentPresenter.ContentTemplateProperty] = x[~TreeDataGridTemplateCell.EditingTemplateProperty],
                            })),
                    },
                });
                window.UpdateLayout();
                ClickRow(target, 5);
                var cell = Assert.IsType<TreeDataGridTemplateCell>(target.TryGetCell(0, 5));
                cell.BeginEdit();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                // An editor that handles no key itself, so every key below would reach the grid.
                var editor = cell.GetVisualDescendants().OfType<Border>().Single(x => x.Focusable);
                editor.Focus();

                // Page Up/Down (the selection's tunnel handler), the arrows and End (its bubble
                // handler) from inside the editor: the selection stays and the edit goes on.
                foreach (var key in new[] { Key.PageDown, Key.Down, Key.PageUp, Key.Up, Key.End })
                {
                    PressKey(window, key);
                    Assert.Equal(new[] { new IndexPath(5) }, target.RowSelection!.SelectedIndexes);
                    Assert.True(cell.IsEditing);
                    Assert.True(editor.IsFocused);
                }

                // Once the edit ends, the same keys move the selection again.
                cell.CancelEdit();
                cell.Focus();
                PressKey(window, Key.Down);
                Assert.Equal(new[] { new IndexPath(6) }, target.RowSelection!.SelectedIndexes);
            }
        }
    }
}
