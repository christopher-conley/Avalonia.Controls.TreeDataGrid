using System.Linq;
using Avalonia.Controls.Selection;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Xunit;
using Enumerable = System.Linq.Enumerable;

namespace Avalonia.Controls.TreeDataGridTests
{
    public partial class TreeDataGridTests_Flat
    {
        public class KeyboardFirstLast
        {
            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_End_Selects_Focuses_And_Scrolls_To_The_Last_Row()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 5);
                PressKey(window, Key.End, KeyModifiers.Control);

                Assert.Equal(new[] { new IndexPath(99) }, target.RowSelection!.SelectedIndexes);
                Assert.True(((ScrollViewer)target.Scroll!).Offset.Y > 0);
                AssertFocusedRow(window, 99);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Home_Selects_Focuses_And_Scrolls_To_The_First_Row()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 5);
                PressKey(window, Key.End, KeyModifiers.Control);
                PressKey(window, Key.Home, KeyModifiers.Control);

                Assert.Equal(new[] { new IndexPath(0) }, target.RowSelection!.SelectedIndexes);
                Assert.Equal(0, ((ScrollViewer)target.Scroll!).Offset.Y);
                AssertFocusedRow(window, 0);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Home_And_End_Still_Go_To_The_First_And_Last_Row()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 5);
                PressKey(window, Key.End);
                Assert.Equal(new[] { new IndexPath(99) }, target.RowSelection!.SelectedIndexes);

                PressKey(window, Key.Home);
                Assert.Equal(new[] { new IndexPath(0) }, target.RowSelection.SelectedIndexes);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Ctrl_End_And_Home_Extend_The_Selection_From_The_Anchor()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 5);
                PressKey(window, Key.End, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(Enumerable.Range(5, 95), target.RowSelection!.SelectedIndexes.Select(x => x[0]));
                AssertFocusedRow(window, 99);

                // Ctrl+Shift adds the range from the anchor (row 5) to the selection rather than
                // replacing it, so rows 6 to 99 stay selected.
                PressKey(window, Key.Home, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(Enumerable.Range(0, 100), target.RowSelection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(5), target.RowSelection.RangeAnchorIndex);
                AssertFocusedRow(window, 0);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Ctrl_End_Only_Moves_In_Single_Selection_Mode()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;

                target.RowSelection!.SingleSelect = true;
                ClickRow(target, 5);
                PressKey(window, Key.End, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(new[] { new IndexPath(99) }, target.RowSelection.SelectedIndexes);
            }

            private static void AssertFocusedRow(TopLevel window, int rowIndex)
            {
                var focused = window.FocusManager!.GetFocusedElement() as Control;
                var cell = Assert.IsAssignableFrom<Avalonia.Controls.Primitives.TreeDataGridCell>(focused);
                Assert.Equal(rowIndex, cell.RowIndex);
            }
        }
    }
}
