using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using Avalonia.Collections;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Selection;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using Enumerable = System.Linq.Enumerable;

namespace Avalonia.Controls.TreeDataGridTests
{
    public partial class TreeDataGridTests_Flat
    {
        public class RangeSelection
        {
            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Click_Selects_From_The_Range_Anchor_Down_And_Up()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = target.RowSelection!;

                ClickRow(target, 3);
                ClickRow(target, 7, KeyModifiers.Shift);

                Assert.Equal(new[] { 3, 4, 5, 6, 7 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(3), selection.SelectedIndex);
                Assert.Equal(new IndexPath(7), selection.AnchorIndex);
                Assert.Equal(new IndexPath(3), selection.RangeAnchorIndex);
                Assert.Equal(5, selection.Count);

                ClickRow(target, 1, KeyModifiers.Shift);

                Assert.Equal(new[] { 1, 2, 3 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(3), selection.SelectedIndex);
                Assert.Equal(new IndexPath(1), selection.AnchorIndex);
                Assert.Equal(new IndexPath(3), selection.RangeAnchorIndex);
                Assert.Equal(3, selection.Count);
                AssertInteractionSelection(target, 1, 2, 3);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Down_And_Up_Extend_And_Shrink_The_Range()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;

                ClickRow(target, 5);
                PressKey(window, Key.Down, KeyModifiers.Shift);
                PressKey(window, Key.Down, KeyModifiers.Shift);

                Assert.Equal(new[] { 5, 6, 7 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(7), selection.AnchorIndex);

                PressKey(window, Key.Up, KeyModifiers.Shift);
                PressKey(window, Key.Up, KeyModifiers.Shift);
                PressKey(window, Key.Up, KeyModifiers.Shift);

                Assert.Equal(new[] { 4, 5 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(5), selection.SelectedIndex);
                Assert.Equal(new IndexPath(4), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Range_Raises_One_SelectionChanged_With_Only_The_Changes()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = (ITreeDataGridRowSelectionModel<Model>)target.RowSelection!;
                var events = new List<TreeSelectionModelSelectionChangedEventArgs<Model>>();

                ClickRow(target, 3);
                selection.SelectionChanged += (_, e) => events.Add(e);

                // Extending keeps row 3 selected: only the new rows are reported.
                ClickRow(target, 8, KeyModifiers.Shift);

                var e = Assert.Single(events);
                Assert.Equal(new[] { 4, 5, 6, 7, 8 }, e.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new[] { 4, 5, 6, 7, 8 }, e.SelectedItems.Select(x => x!.Id));
                Assert.Empty(e.DeselectedIndexes);

                // Shrinking reports only the rows that left the range.
                events.Clear();
                ClickRow(target, 5, KeyModifiers.Shift);

                e = Assert.Single(events);
                Assert.Empty(e.SelectedIndexes);
                Assert.Equal(new[] { 6, 7, 8 }, e.DeselectedIndexes.Select(x => x[0]));
                Assert.Equal(new[] { 6, 7, 8 }, e.DeselectedItems.Select(x => x!.Id));

                // A range on the other side of the anchor replaces the old one.
                events.Clear();
                ClickRow(target, 1, KeyModifiers.Shift);

                e = Assert.Single(events);
                Assert.Equal(new[] { 1, 2 }, e.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new[] { 4, 5 }, e.DeselectedIndexes.Select(x => x[0]));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Click_Replaces_A_Ctrl_Click_Selection()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

                ClickRow(target, 10);
                ClickRow(target, 2, command);
                ClickRow(target, 4, KeyModifiers.Shift);

                // As in Windows, the Ctrl+click moved the range anchor to row 2, so the range
                // runs from there and the plain-clicked row 10 outside it is deselected.
                Assert.Equal(new[] { 2, 3, 4 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(2), selection.SelectedIndex);
                Assert.Equal(new IndexPath(2), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(4), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Click_After_A_Ctrl_Click_Selects_From_The_Ctrl_Clicked_Row()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

                ClickRow(target, 2);
                ClickRow(target, 7, command);

                Assert.Equal(new IndexPath(7), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(7), selection.AnchorIndex);

                ClickRow(target, 10, KeyModifiers.Shift);

                Assert.Equal(new[] { 7, 8, 9, 10 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(7), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(10), selection.AnchorIndex);
                AssertInteractionSelection(target, 7, 8, 9, 10);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Shift_Click_After_A_Ctrl_Click_Adds_From_The_Ctrl_Clicked_Row()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = (ITreeDataGridRowSelectionModel<Model>)target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;
                var events = new List<TreeSelectionModelSelectionChangedEventArgs<Model>>();

                ClickRow(target, 2);
                ClickRow(target, 7, command);
                selection.SelectionChanged += (_, e) => events.Add(e);
                ClickRow(target, 10, command | KeyModifiers.Shift);

                Assert.Equal(new[] { 2, 7, 8, 9, 10 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(7), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(10), selection.AnchorIndex);
                var e = Assert.Single(events);
                Assert.Equal(new[] { 8, 9, 10 }, e.SelectedIndexes.Select(x => x[0]));
                Assert.Empty(e.DeselectedIndexes);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Click_That_Deselects_Still_Moves_The_Anchors()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = (ITreeDataGridRowSelectionModel<Model>)target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;
                var events = new List<TreeSelectionModelSelectionChangedEventArgs<Model>>();

                ClickRow(target, 2);
                ClickRow(target, 7, command);
                ClickRow(target, 12, command);
                selection.SelectionChanged += (_, e) => events.Add(e);
                ClickRow(target, 7, command);

                // Row 7 is deselected and both anchors move to it (Windows sets the selection
                // mark and the focus on a Ctrl+click either way), in one batched change.
                Assert.Equal(new[] { 2, 12 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(7), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(7), selection.AnchorIndex);
                var e = Assert.Single(events);
                Assert.Empty(e.SelectedIndexes);
                Assert.Equal(new[] { 7 }, e.DeselectedIndexes.Select(x => x[0]));

                // A Shift+click then selects from the deselected row.
                ClickRow(target, 9, KeyModifiers.Shift);

                Assert.Equal(new[] { 7, 8, 9 }, selection.SelectedIndexes.Select(x => x[0]));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Down_After_A_Ctrl_Click_Extends_From_The_Ctrl_Clicked_Row()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

                ClickRow(target, 2);
                ClickRow(target, 7, command);
                PressKey(window, Key.Down, KeyModifiers.Shift);
                PressKey(window, Key.Down, KeyModifiers.Shift);

                Assert.Equal(new[] { 7, 8, 9 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(7), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(9), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Click_Cancelled_By_SelectionChanging_Leaves_The_Anchors()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

                ClickRow(target, 2);
                target.SelectionChanging += (_, e) => e.Cancel = true;
                ClickRow(target, 7, command);

                Assert.Equal(new[] { new IndexPath(2) }, selection.SelectedIndexes);
                Assert.Equal(new IndexPath(2), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(2), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Range_Is_Not_Applied_When_SelectionChanging_Cancels()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;

                ClickRow(target, 3);
                target.SelectionChanging += (_, e) => e.Cancel = true;
                ClickRow(target, 8, KeyModifiers.Shift);
                PressKey(window, Key.End, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(new[] { new IndexPath(3) }, selection.SelectedIndexes);
                Assert.Equal(new IndexPath(3), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Range_In_A_Sorted_Source_Selects_The_Displayed_Rows()
            {
                var (target, _) = CreateTarget(itemCount: 25);
                var source = (FlatTreeDataGridSource<Model>)target.Source!;
                var selection = target.RowSelection!;

                // Sorted by title the rows are "Item 0", "Item 1", "Item 10" ... "Item 19",
                // "Item 2", "Item 20" ... so a run of rows is not a run of model indexes.
                ((ITreeDataGridSource)source).SortBy(source.Columns[1], ListSortDirection.Ascending);
                target.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                ClickRow(target, 1);
                ClickRow(target, 13, KeyModifiers.Shift);

                var expected = new[] { 1, 2, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 };
                Assert.Equal(expected, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(expected.Length, selection.Count);
                Assert.Equal(new IndexPath(1), selection.SelectedIndex);
                Assert.Equal(new IndexPath(20), selection.AnchorIndex);
                AssertInteractionSelection(target, Enumerable.Range(1, 13).ToArray());

                // Upward from the same anchor.
                ClickRow(target, 0, KeyModifiers.Shift);

                Assert.Equal(new[] { 0, 1 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(1), selection.SelectedIndex);
                Assert.Equal(new IndexPath(0), selection.AnchorIndex);
                AssertInteractionSelection(target, 0, 1);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Range_In_A_Hierarchical_Source_Crosses_Parents()
            {
                var (target, source) = CreateHierarchicalTarget();
                var selection = source.RowSelection!;

                // Rows: 0, 1, 1.0, 1.1, 1.2, 2, 2.0, 2.1, 2.2, 3.
                ClickRow(target, 2);
                ClickRow(target, 7, KeyModifiers.Shift);

                Assert.Equal(
                    new[] { "1.0", "1.1", "1.2", "2", "2.0", "2.1" },
                    selection.SelectedIndexes.Select(Format).OrderBy(x => x));
                Assert.Equal(6, selection.Count);
                Assert.Equal(new IndexPath(1, 0), selection.SelectedIndex);
                Assert.Equal(new IndexPath(2, 1), selection.AnchorIndex);
                AssertInteractionSelection(target, 2, 3, 4, 5, 6, 7);

                // The children of a collapsed row keep their selection state.
                Assert.False(selection.IsSelected(new IndexPath(0, 0)));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_Range_In_A_Sorted_Hierarchical_Source_Selects_The_Displayed_Rows()
            {
                var (target, source) = CreateHierarchicalTarget();
                var selection = source.RowSelection!;

                // Rows: 3, 2, 2.2, 2.1, 2.0, 1, 1.2, 1.1, 1.0, 0.
                ((ITreeDataGridSource)source).SortBy(source.Columns[0], ListSortDirection.Descending);
                target.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                ClickRow(target, 3);
                ClickRow(target, 7, KeyModifiers.Shift);

                Assert.Equal(
                    new[] { "1", "1.1", "1.2", "2.0", "2.1" },
                    selection.SelectedIndexes.Select(Format).OrderBy(x => x));
                Assert.Equal(new IndexPath(2, 1), selection.SelectedIndex);
                Assert.Equal(new IndexPath(1, 1), selection.AnchorIndex);
                AssertInteractionSelection(target, 3, 4, 5, 6, 7);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Cell_SetSelectedRange_In_A_Sorted_Source_Selects_The_Displayed_Rows()
            {
                var (target, _) = CreateTarget(itemCount: 25);
                var source = (FlatTreeDataGridSource<Model>)target.Source!;
                var selection = new TreeDataGridCellSelectionModel<Model>(source);
                source.Selection = selection;

                // Sorted by title, rows 1 to 13 are items 1, 10 ... 19, 2 and 20.
                ((ITreeDataGridSource)source).SortBy(source.Columns[1], ListSortDirection.Ascending);
                selection.SetSelectedRange(new CellIndex(0, new IndexPath(1)), 2, 13);

                var expected = new[] { 1, 2, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20 };

                for (var i = 0; i < 25; ++i)
                {
                    Assert.Equal(expected.Contains(i), selection.IsSelected(new CellIndex(0, new IndexPath(i))));
                    Assert.Equal(expected.Contains(i), selection.IsSelected(new CellIndex(1, new IndexPath(i))));
                }

                Assert.Equal(26, selection.Count);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Cell_SetSelectedRange_Starting_Where_Row_And_Model_Indexes_Differ()
            {
                var (target, _) = CreateTarget(itemCount: 25);
                var source = (FlatTreeDataGridSource<Model>)target.Source!;
                var selection = new TreeDataGridCellSelectionModel<Model>(source);
                source.Selection = selection;

                // Sorted by title, rows 2 to 4 are items 10, 11 and 12, and item 2 is row 12.
                ((ITreeDataGridSource)source).SortBy(source.Columns[1], ListSortDirection.Ascending);
                selection.SetSelectedRange(new CellIndex(0, new IndexPath(10)), 2, 3);

                var expected = new[] { 10, 11, 12 };

                for (var i = 0; i < 25; ++i)
                {
                    Assert.Equal(expected.Contains(i), selection.IsSelected(new CellIndex(0, new IndexPath(i))));
                    Assert.Equal(expected.Contains(i), selection.IsSelected(new CellIndex(1, new IndexPath(i))));
                }

                Assert.Equal(6, selection.Count);
                Assert.Equal(new CellIndex(0, new IndexPath(10)), selection.SelectedIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shift_PageDown_And_PageUp_Extend_The_Range_From_The_Anchor()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;

                ClickRow(target, 2);
                PressKey(window, Key.PageDown, KeyModifiers.Shift);

                var first = selection.AnchorIndex[0];
                Assert.True(first > 2);
                Assert.Equal(Enumerable.Range(2, first - 1), selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(2), selection.SelectedIndex);
                Assert.Equal(new IndexPath(2), selection.RangeAnchorIndex);

                // A second page moves on from the end of the range, not from where it started.
                PressKey(window, Key.PageDown, KeyModifiers.Shift);

                var second = selection.AnchorIndex[0];
                Assert.True(second > first);
                Assert.Equal(Enumerable.Range(2, second - 1), selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(2), selection.RangeAnchorIndex);

                // Paging back up shrinks the range toward the anchor.
                PressKey(window, Key.PageUp, KeyModifiers.Shift);

                var third = selection.AnchorIndex[0];
                Assert.True(third < second);
                var low = System.Math.Min(2, third);
                Assert.Equal(
                    Enumerable.Range(low, System.Math.Abs(third - 2) + 1),
                    selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(2), selection.RangeAnchorIndex);

                // Plain PageDown still selects the one row it lands on.
                PressKey(window, Key.PageDown);

                Assert.Single(selection.SelectedIndexes);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Shift_PageDown_Adds_The_Range_To_The_Selection()
            {
                var (target, _) = CreateTarget(itemCount: 100);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;
                var command = window.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;

                ClickRow(target, 0);
                ClickRow(target, 3, command);
                PressKey(window, Key.PageDown, KeyModifiers.Control | KeyModifiers.Shift);

                // Row 0, selected before, stays; the range runs from the range anchor (row 3,
                // where the Ctrl+click moved it).
                var end = selection.AnchorIndex[0];
                Assert.True(end > 3);
                Assert.Equal(
                    new[] { 0 }.Concat(Enumerable.Range(3, end - 2)),
                    selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(3), selection.RangeAnchorIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Shift_Click_Adds_The_Range_To_The_Selection()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var selection = (ITreeDataGridRowSelectionModel<Model>)target.RowSelection!;
                var command = TopLevel.GetTopLevel(target)!.GetPlatformSettings()!.HotkeyConfiguration.CommandModifiers;
                var events = new List<TreeSelectionModelSelectionChangedEventArgs<Model>>();

                ClickRow(target, 2);
                ClickRow(target, 10, command);
                selection.SelectionChanged += (_, e) => events.Add(e);
                ClickRow(target, 15, command | KeyModifiers.Shift);

                Assert.Equal(new[] { 2, 10, 11, 12, 13, 14, 15 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(2), selection.SelectedIndex);
                Assert.Equal(new IndexPath(10), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(15), selection.AnchorIndex);
                var e = Assert.Single(events);
                Assert.Equal(new[] { 11, 12, 13, 14, 15 }, e.SelectedIndexes.Select(x => x[0]));
                Assert.Empty(e.DeselectedIndexes);

                // From the same anchor, upward: rows 7 to 9 are added and the rest stays.
                events.Clear();
                ClickRow(target, 7, command | KeyModifiers.Shift);

                Assert.Equal(new[] { 2, 7, 8, 9, 10, 11, 12, 13, 14, 15 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(10), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(7), selection.AnchorIndex);
                e = Assert.Single(events);
                Assert.Equal(new[] { 7, 8, 9 }, e.SelectedIndexes.Select(x => x[0]));
                Assert.Empty(e.DeselectedIndexes);

                // Cancelled by SelectionChanging: nothing changes.
                CancelEventHandler cancel = (_, c) => c.Cancel = true;
                target.SelectionChanging += cancel;
                events.Clear();
                ClickRow(target, 18, command | KeyModifiers.Shift);
                target.SelectionChanging -= cancel;

                Assert.Empty(events);
                Assert.Equal(10, selection.Count);

                // A plain Shift+click still replaces the selection with the anchor range.
                ClickRow(target, 12, KeyModifiers.Shift);

                Assert.Equal(new[] { 10, 11, 12 }, selection.SelectedIndexes.Select(x => x[0]));
                AssertInteractionSelection(target, 10, 11, 12);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_Shift_Down_And_Up_Add_To_The_Selection()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;
                var selection = target.RowSelection!;

                ClickRow(target, 10);
                PressKey(window, Key.Down, KeyModifiers.Control | KeyModifiers.Shift);
                PressKey(window, Key.Down, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(new[] { 10, 11, 12 }, selection.SelectedIndexes.Select(x => x[0]));

                // Going back up past the anchor adds rows; the ones below it are not deselected.
                PressKey(window, Key.Up, KeyModifiers.Control | KeyModifiers.Shift);
                PressKey(window, Key.Up, KeyModifiers.Control | KeyModifiers.Shift);
                PressKey(window, Key.Up, KeyModifiers.Control | KeyModifiers.Shift);

                Assert.Equal(new[] { 9, 10, 11, 12 }, selection.SelectedIndexes.Select(x => x[0]));
                Assert.Equal(new IndexPath(10), selection.RangeAnchorIndex);
                Assert.Equal(new IndexPath(9), selection.AnchorIndex);
            }

            [AvaloniaFact(Timeout = 60000)]
            public void Shift_Ctrl_End_On_100000_Rows()
            {
                const int count = 100_000;
                var (target, _) = CreateTarget(itemCount: count);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 0);

                var stopwatch = Stopwatch.StartNew();
                PressKey(window, Key.End, KeyModifiers.Control | KeyModifiers.Shift);
                stopwatch.Stop();

                Assert.Equal(count, target.RowSelection!.Count);
                Assert.Equal(new IndexPath(0), target.RowSelection.SelectedIndex);
                Assert.Equal(new IndexPath(count - 1), target.RowSelection.AnchorIndex);

                // Informational: the time Shift+Ctrl+End takes on 100,000 rows.
                TestContext.Current.SendDiagnosticMessage(
                    "Shift+Ctrl+End on {0} rows: {1:F2} ms", count, stopwatch.Elapsed.TotalMilliseconds);
                TestContext.Current.TestOutputHelper?.WriteLine(
                    $"Shift+Ctrl+End on {count} rows: {stopwatch.Elapsed.TotalMilliseconds:F2} ms");
            }

            private static string Format(IndexPath index) => string.Join(".", index);

            private static (TreeDataGrid, HierarchicalTreeDataGridSource<Node>) CreateHierarchicalTarget()
            {
                var roots = new AvaloniaList<Node>(Enumerable.Range(0, 4).Select(i => new Node
                {
                    Id = i * 10,
                    Children = new AvaloniaList<Node>(
                        Enumerable.Range(0, 3).Select(j => new Node { Id = (i * 10) + j })),
                }));
                var source = new HierarchicalTreeDataGridSource<Node>(roots)
                {
                    Columns =
                    {
                        new HierarchicalExpanderColumn<Node>(
                            new TextColumn<Node, int>("ID", x => x.Id),
                            x => x.Children),
                        new TextColumn<Node, int>("Other", x => x.Id),
                    },
                };
                source.RowSelection!.SingleSelect = false;
                source.Expand(new IndexPath(1));
                source.Expand(new IndexPath(2));

                var target = new TreeDataGrid
                {
                    Template = TestTemplates.TreeDataGridTemplate(),
                    Source = source,
                };
                var window = new TestWindow(target)
                {
                    Styles =
                    {
                        TestTemplates.TreeDataGridExpanderCellStyle,
                        new Style(x => x.Is<TreeDataGridRow>())
                        {
                            Setters = { new Setter(TreeDataGridRow.TemplateProperty, TestTemplates.TreeDataGridRowTemplate()) }
                        },
                        new Style(x => x.Is<TreeDataGridCell>())
                        {
                            Setters = { new Setter(TreeDataGridCell.HeightProperty, 10.0) }
                        },
                    }
                };
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                return (target, source);
            }

            private class Node
            {
                public int Id { get; set; }
                public AvaloniaList<Node>? Children { get; set; }
            }
        }
    }
}
