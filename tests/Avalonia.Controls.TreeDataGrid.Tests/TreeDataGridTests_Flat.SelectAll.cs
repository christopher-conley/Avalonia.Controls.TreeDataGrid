using System.Diagnostics;
using System.Linq;
using Avalonia.Collections;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Selection;
using Avalonia.Headless;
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
        public class SelectAll
        {
            [AvaloniaFact(Timeout = 10000)]
            public void SelectAll_Selects_Every_Row_And_Keeps_The_Existing_Selection()
            {
                var (target, items) = CreateTarget(itemCount: 20);
                var selection = target.RowSelection!;

                selection.Select(new IndexPath(3));
                selection.Select(new IndexPath(7));
                selection.SelectAll();

                Assert.Equal(20, selection.Count);
                Assert.Equal(new IndexPath(3), selection.SelectedIndex);
                Assert.Equal(Enumerable.Range(0, 20).Select(x => new IndexPath(x)), selection.SelectedIndexes);
                Assert.Equal(items.Cast<object>(), selection.SelectedItems.Cast<object>());
                AssertInteractionSelection(target, Enumerable.Range(0, 20).ToArray());
            }

            [AvaloniaFact(Timeout = 10000)]
            public void SelectAll_Raises_SelectionChanged_With_Only_The_Newly_Selected_Rows()
            {
                var (target, _) = CreateTarget(itemCount: 5);
                var selection = (ITreeDataGridRowSelectionModel<Model>)target.RowSelection!;
                TreeSelectionModelSelectionChangedEventArgs<Model>? args = null;

                selection.Select(new IndexPath(1));
                selection.SelectionChanged += (_, e) => args = e;
                selection.SelectAll();

                Assert.NotNull(args);
                Assert.Equal(new[] { 0, 2, 3, 4 }, args!.SelectedIndexes.Select(x => x[0]));
                Assert.Empty(args.DeselectedIndexes);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void SelectAll_Selects_Every_Row_When_Sorted()
            {
                var (target, _) = CreateTarget(itemCount: 10);
                var source = (FlatTreeDataGridSource<Model>)target.Source!;

                ((ITreeDataGridSource)source).SortBy(source.Columns[0], System.ComponentModel.ListSortDirection.Descending);
                target.RowSelection!.SelectAll();

                Assert.Equal(10, target.RowSelection.Count);
                AssertInteractionSelection(target, Enumerable.Range(0, 10).ToArray());
            }

            [AvaloniaFact(Timeout = 10000)]
            public void SelectAll_Does_Nothing_In_Single_Selection_Mode()
            {
                var (target, _) = CreateTarget(itemCount: 10);
                var selection = target.RowSelection!;

                selection.SingleSelect = true;
                selection.SelectedIndex = new IndexPath(4);
                selection.SelectAll();

                Assert.Equal(1, selection.Count);
                Assert.Equal(new IndexPath(4), selection.SelectedIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_A_Selects_Every_Row()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 2);
                PressSelectAll(window);

                Assert.Equal(20, target.RowSelection!.Count);
                AssertInteractionSelection(target, Enumerable.Range(0, 20).ToArray());
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_A_Does_Nothing_In_Single_Selection_Mode()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;

                target.RowSelection!.SingleSelect = true;
                ClickRow(target, 2);
                PressSelectAll(window);

                Assert.Equal(1, target.RowSelection.Count);
                Assert.Equal(new IndexPath(2), target.RowSelection.SelectedIndex);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Ctrl_A_Is_Not_Applied_When_SelectionChanging_Cancels()
            {
                var (target, _) = CreateTarget(itemCount: 20);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 2);
                target.SelectionChanging += (_, e) => e.Cancel = true;
                PressSelectAll(window);

                Assert.Equal(1, target.RowSelection!.Count);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void A_Fresh_Grid_Allows_Multiple_Selection_Without_Setup()
            {
                var items = new AvaloniaList<Model>(Enumerable.Range(0, 20).Select(x => new Model { Id = x, Title = "Item " + x }));
                var source = new FlatTreeDataGridSource<Model>(items)
                {
                    Columns = { new TextColumn<Model, int>("ID", x => x.Id) },
                };
                var target = new TreeDataGrid
                {
                    Template = TestTemplates.TreeDataGridTemplate(),
                    Source = source,
                };
                var window = new TestWindow(target)
                {
                    Styles =
                    {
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

                Assert.False(source.RowSelection!.SingleSelect);

                // Shift+click extends the selection.
                ClickRow(target, 1);
                ClickRow(target, 4, KeyModifiers.Shift);
                Assert.Equal(new[] { 1, 2, 3, 4 }, source.RowSelection.SelectedIndexes.Select(x => x[0]));

                // Ctrl+A selects every row.
                PressSelectAll(window);
                Assert.Equal(20, source.RowSelection.Count);
            }

            [AvaloniaFact(Timeout = 60000)]
            public void SelectAll_On_100000_Rows()
            {
                const int count = 100_000;
                var (target, _) = CreateTarget(itemCount: count);
                var window = TopLevel.GetTopLevel(target)!;

                ClickRow(target, 0);

                var stopwatch = Stopwatch.StartNew();
                PressSelectAll(window);
                stopwatch.Stop();

                Assert.Equal(count, target.RowSelection!.Count);
                Assert.True(target.RowSelection.IsSelected(new IndexPath(count - 1)));

                // Informational: the time Ctrl+A takes on 100,000 rows.
                TestContext.Current.SendDiagnosticMessage(
                    "Ctrl+A on {0} rows: {1:F2} ms", count, stopwatch.Elapsed.TotalMilliseconds);
                TestContext.Current.TestOutputHelper?.WriteLine(
                    $"Ctrl+A on {count} rows: {stopwatch.Elapsed.TotalMilliseconds:F2} ms");
            }

            private static void PressSelectAll(TopLevel window)
            {
                var hotkeys = window.GetPlatformSettings()!.HotkeyConfiguration;
                var gesture = hotkeys.SelectAll.First();
                window.KeyPress(gesture.Key, (RawInputModifiers)gesture.KeyModifiers, PhysicalKey.A, "a");
                window.KeyRelease(gesture.Key, (RawInputModifiers)gesture.KeyModifiers, PhysicalKey.A, "a");
            }
        }

        private static void ClickRow(TreeDataGrid target, int rowIndex, KeyModifiers modifiers = KeyModifiers.None)
        {
            var row = target.TryGetRow(rowIndex) ?? (TreeDataGridRow)target.RowsPresenter!.BringIntoView(rowIndex)!;
            var cell = row.CellsPresenter!.TryGetElement(0)!;
            var window = TopLevel.GetTopLevel(target)!;
            var point = cell.TranslatePoint(new Point(2, 2), window)!.Value;

            EnsureCellsHitTestable(window);
            window.MouseDown(point, MouseButton.Left, (RawInputModifiers)modifiers);
            window.MouseUp(point, MouseButton.Left, (RawInputModifiers)modifiers);
            cell.Focus();
        }

        private static void EnsureCellsHitTestable(TopLevel window)
        {
            if (window.Styles.OfType<Style>().Any(x => x.Resources.ContainsKey(HitTestableMarker)))
                return;

            window.Styles.Add(new Style(x => x.OfType<TreeDataGridCellsPresenter>())
            {
                Resources = { [HitTestableMarker] = true },
                Setters = { new Setter(TreeDataGridCellsPresenter.BackgroundProperty, Avalonia.Media.Brushes.Transparent) }
            });
            window.UpdateLayout();
        }

        private const string HitTestableMarker = "TreeDataGridTests_HitTestable";

        private static void PressKey(TopLevel window, Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
            window.KeyRelease(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
        }
    }
}
