using System.ComponentModel;
using System.Linq;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Selection;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Avalonia.Controls.TreeDataGridTests
{
    public partial class TreeDataGridTests_Flat
    {
        public class ColumnVisibility
        {
            [AvaloniaFact(Timeout = 10000)]
            public void Hidden_Column_Takes_No_Width_And_Has_No_Header_Or_Cells()
            {
                var (target, _) = CreateTarget(columns: PixelColumns());
                var columns = (ColumnList<Model>)target.Columns!;
                var hidden = (ColumnBase<Model>)columns[1];

                hidden.IsVisible = false;
                Layout(target);

                // The column stays in the list, at its index, with its width.
                Assert.Same(hidden, columns[1]);
                Assert.Equal(3, columns.Count);
                Assert.Equal(80, hidden.ActualWidth);

                // No header for it, and the next header moves into its place.
                var headers = GetHeaders(target);
                Assert.Equal(new[] { 0, 2 }, headers.Select(x => x.ColumnIndex));
                Assert.Equal(new[] { 0.0, 60.0 }, headers.Select(x => x.Bounds.X));

                // No cell for it in any row, and the next cell moves into its place.
                foreach (var row in GetRows(target))
                {
                    var cells = GetCells(row);
                    Assert.Equal(new[] { 0, 2 }, cells.Select(x => x.ColumnIndex));
                    Assert.Equal(new[] { 0.0, 60.0 }, cells.Select(x => x.Bounds.X));
                }

                // The content is narrower by the hidden column's width.
                Assert.Equal(130, ((ScrollViewer)target.Scroll!).Extent.Width);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Hidden_Columns_Past_The_Viewport_Take_No_Width()
            {
                var (target, _) = CreateTarget(columns:
                [
                    new TextColumn<Model, int>("A", x => x.Id, width: new GridLength(60, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("B", x => x.Title, width: new GridLength(80, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("C", x => x.Title, width: new GridLength(70, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("D", x => x.Title, width: new GridLength(50, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("E", x => x.Title, width: new GridLength(50, GridUnitType.Pixel)),
                ]);
                var columns = (ColumnList<Model>)target.Columns!;

                ((ColumnBase<Model>)columns[3]).IsVisible = false;
                ((ColumnBase<Model>)columns[4]).IsVisible = false;
                Layout(target);

                Assert.Equal(210, ((ScrollViewer)target.Scroll!).Extent.Width);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Shown_Column_Comes_Back_With_Its_Previous_Width()
            {
                var (target, _) = CreateTarget(columns: PixelColumns());
                var columns = (ColumnList<Model>)target.Columns!;
                var column = (ColumnBase<Model>)columns[1];

                // A width the user gave it.
                columns.SetColumnWidth(1, new GridLength(95, GridUnitType.Pixel));
                Layout(target);

                column.IsVisible = false;
                Layout(target);
                column.IsVisible = true;
                Layout(target);

                Assert.Equal(95, column.ActualWidth);
                // The third column starts past the 100 pixel viewport, so it is not realized.
                Assert.Equal(new[] { 0, 1 }, GetHeaders(target).Select(x => x.ColumnIndex));
                Assert.Equal(new[] { 0.0, 60.0 }, GetHeaders(target).Select(x => x.Bounds.X));
                Assert.Equal(95, GetHeaders(target)[1].Bounds.Width);
                Assert.Equal(new[] { 0, 1 }, GetCells(GetRows(target).First()).Select(x => x.ColumnIndex));
                Assert.Equal(70, columns[2].ActualWidth);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Hidden_Star_Column_Gives_Its_Space_To_The_Other_Star_Columns()
            {
                var (target, _) = CreateTarget(columns:
                [
                    new TextColumn<Model, int>("ID", x => x.Id, width: new GridLength(30, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("A", x => x.Title, width: new GridLength(1, GridUnitType.Star)),
                    new TextColumn<Model, string?>("B", x => x.Title, width: new GridLength(1, GridUnitType.Star)),
                ]);
                var columns = (ColumnList<Model>)target.Columns!;
                Assert.Equal(35, columns[1].ActualWidth);
                Assert.Equal(35, columns[2].ActualWidth);

                ((ColumnBase<Model>)columns[2]).IsVisible = false;
                Layout(target);

                Assert.Equal(70, columns[1].ActualWidth);
                Assert.Equal(new[] { 0, 1 }, GetHeaders(target).Select(x => x.ColumnIndex));

                ((ColumnBase<Model>)columns[2]).IsVisible = true;
                Layout(target);

                Assert.Equal(35, columns[1].ActualWidth);
                Assert.Equal(35, columns[2].ActualWidth);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Hiding_A_Column_Does_Not_Change_Sorting_Or_Column_Order()
            {
                var (target, items) = CreateTarget(columns: PixelColumns(), itemCount: 10);
                var source = (FlatTreeDataGridSource<Model>)target.Source!;
                var column = (ColumnBase<Model>)source.Columns[0];

                ((ITreeDataGridSource)source).SortBy(column, ListSortDirection.Descending);
                column.IsVisible = false;
                Layout(target);

                Assert.Equal(ListSortDirection.Descending, column.SortDirection);
                Assert.Equal(new[] { "ID", "Title", "Extra" }, source.Columns.Cast<IColumn>().Select(x => (string)x.Header!));
                Assert.Equal(9, ((IRow<Model>)source.Rows[0]).Model.Id);

                // Sorting by the hidden column still works.
                ((ITreeDataGridSource)source).SortBy(column, ListSortDirection.Ascending);
                Assert.Equal(0, ((IRow<Model>)source.Rows[0]).Model.Id);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Cell_Keyboard_Navigation_Skips_Hidden_Columns()
            {
                var (target, _) = CreateTarget(columns: PixelColumns());
                var source = (FlatTreeDataGridSource<Model>)target.Source!;
                var selection = new TreeDataGridCellSelectionModel<Model>(source);
                source.Selection = selection;
                var window = TopLevel.GetTopLevel(target)!;

                ((ColumnBase<Model>)source.Columns[1]).IsVisible = false;
                Layout(target);

                selection.SelectedIndex = new CellIndex(0, new IndexPath(0));
                target.TryGetCell(0, 0)!.Focus();
                Assert.Equal(new CellIndex(0, new IndexPath(0)), selection.SelectedIndex);

                PressKey(window, Key.Right);
                Assert.Equal(new CellIndex(2, new IndexPath(0)), selection.SelectedIndex);

                PressKey(window, Key.Left);
                Assert.Equal(new CellIndex(0, new IndexPath(0)), selection.SelectedIndex);
            }

            private static IColumn<Model>[] PixelColumns() =>
            [
                new TextColumn<Model, int>("ID", x => x.Id, width: new GridLength(60, GridUnitType.Pixel)),
                new TextColumn<Model, string?>("Title", x => x.Title, width: new GridLength(80, GridUnitType.Pixel)),
                new TextColumn<Model, string?>("Extra", x => x.Title, width: new GridLength(70, GridUnitType.Pixel)),
            ];

            private static TreeDataGridColumnHeader[] GetHeaders(TreeDataGrid target)
            {
                return target.ColumnHeadersPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridColumnHeader>()
                    .Where(x => x.IsVisible && x.ColumnIndex >= 0)
                    .OrderBy(x => x.ColumnIndex)
                    .ToArray();
            }

            private static TreeDataGridRow[] GetRows(TreeDataGrid target)
            {
                return target.RowsPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridRow>()
                    .Where(x => x.IsVisible && x.RowIndex >= 0)
                    .ToArray();
            }

            private static TreeDataGridCell[] GetCells(TreeDataGridRow row)
            {
                return row.CellsPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridCell>()
                    .Where(x => x.IsVisible && x.ColumnIndex >= 0)
                    .OrderBy(x => x.ColumnIndex)
                    .ToArray();
            }
        }
    }
}
