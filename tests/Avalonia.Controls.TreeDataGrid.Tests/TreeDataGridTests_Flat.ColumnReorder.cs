using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Avalonia.Controls.TreeDataGridTests
{
    public partial class TreeDataGridTests_Flat
    {
        public class ColumnReorder
        {
            [AvaloniaFact(Timeout = 10000)]
            public void Dragging_A_Header_Reorders_Columns_By_Default()
            {
                var (target, window) = CreateReorderTarget();
                var events = new List<TreeDataGridColumnReorderedEventArgs>();
                target.ColumnReordered += (_, e) => events.Add(e);

                Assert.True(target.CanUserReorderColumns);

                // Drag column A's header over the right half of column C's header.
                var start = HeaderPoint(target, window, 0, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(HeaderPoint(target, window, 0, 20), RawInputModifiers.LeftMouseButton);
                var drop = HeaderPoint(target, window, 2, 25);
                window.MouseMove(drop, RawInputModifiers.LeftMouseButton);

                // While dragging, the drop position is after column C.
                Assert.Equal(3, target.ColumnReorderInsertIndex);

                window.MouseUp(drop, MouseButton.Left);

                Assert.Equal(new[] { "B", "C", "A" }, ColumnNames(target));
                var e = Assert.Single(events);
                Assert.Equal(0, e.OldIndex);
                Assert.Equal(2, e.NewIndex);
                Assert.Equal("A", e.Column.Header);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);

                // The drag did not sort.
                AssertNotSorted(target);

                // The headers and cells follow the new order.
                Layout(target);
                Assert.Equal(new[] { "B", "C", "A" }, HeaderNames(target));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Dragging_A_Header_Shows_Where_It_Will_Land()
            {
                var (target, window) = CreateReorderTarget(withAdornerLayer: true);
                var layer = AdornerLayer.GetAdornerLayer(target)!;

                var start = HeaderPoint(target, window, 0, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(HeaderPoint(target, window, 0, 20), RawInputModifiers.LeftMouseButton);

                // Over the right half of column B: the line is at the boundary between B and C.
                var over = HeaderPoint(target, window, 1, 25);
                window.MouseMove(over, RawInputModifiers.LeftMouseButton);

                var canvas = Assert.Single(layer.Children.OfType<Canvas>());
                var line = Assert.IsType<Rectangle>(Assert.Single(canvas.Children));
                Assert.Equal(60, Canvas.GetLeft(line) + (line.Width / 2), 3);
                Assert.Equal(2, target.ColumnReorderInsertIndex);

                window.MouseUp(over, MouseButton.Left);

                Assert.Empty(layer.Children.OfType<Canvas>());
                Assert.Equal(new[] { "B", "A", "C" }, ColumnNames(target));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Dragging_A_Header_Left_Moves_The_Column_Before_The_Drop_Target()
            {
                var (target, window) = CreateReorderTarget();
                var events = new List<TreeDataGridColumnReorderedEventArgs>();
                target.ColumnReordered += (_, e) => events.Add(e);

                Drag(window, HeaderPoint(target, window, 2, 15), HeaderPoint(target, window, 0, 5));

                Assert.Equal(new[] { "C", "A", "B" }, ColumnNames(target));
                var e = Assert.Single(events);
                Assert.Equal(2, e.OldIndex);
                Assert.Equal(0, e.NewIndex);
                AssertNotSorted(target);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Dragging_A_Header_Does_Nothing_When_CanUserReorderColumns_Is_False()
            {
                var (target, window) = CreateReorderTarget();
                var raised = 0;
                target.ColumnReordered += (_, _) => ++raised;
                target.CanUserReorderColumns = false;

                Drag(window, HeaderPoint(target, window, 0, 10), HeaderPoint(target, window, 2, 25));

                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
                Assert.Equal(0, raised);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                AssertNotSorted(target);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Dropping_A_Header_Where_It_Started_Does_Not_Move_Or_Sort()
            {
                var (target, window) = CreateReorderTarget();
                var raised = 0;
                target.ColumnReordered += (_, _) => ++raised;

                // Past the threshold and back onto the same header.
                var start = HeaderPoint(target, window, 1, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(HeaderPoint(target, window, 2, 25), RawInputModifiers.LeftMouseButton);
                window.MouseMove(start, RawInputModifiers.LeftMouseButton);
                window.MouseUp(start, MouseButton.Left);

                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
                Assert.Equal(0, raised);
                AssertNotSorted(target);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void A_Click_Without_A_Drag_Still_Sorts()
            {
                var (target, window) = CreateReorderTarget();
                var raised = 0;
                target.ColumnReordered += (_, _) => ++raised;

                // A move smaller than the drag threshold is still a click.
                var start = HeaderPoint(target, window, 1, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(start + new Point(1, 0), RawInputModifiers.LeftMouseButton);
                window.MouseUp(start + new Point(1, 0), MouseButton.Left);

                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
                Assert.Equal(0, raised);
                Assert.Equal(ListSortDirection.Ascending, target.Source!.Columns[1].SortDirection);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Dragging_The_Resize_Grip_Resizes_And_Does_Not_Reorder()
            {
                var (target, window) = CreateReorderTarget();
                var raised = 0;
                target.ColumnReordered += (_, _) => ++raised;

                // The grip is the rightmost 5 pixels of the header.
                Drag(window, HeaderPoint(target, window, 0, 28), HeaderPoint(target, window, 0, 28) + new Point(20, 0));

                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
                Assert.Equal(0, raised);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                Assert.True(target.Source!.Columns[0].Width.Value > 30);
                AssertNotSorted(target);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Clicking_A_Sorted_Header_After_A_Reorder_Toggles_Its_Direction()
            {
                var (target, window) = CreateReorderTarget();

                Click(window, HeaderPoint(target, window, 0, 10));
                Assert.Equal(ListSortDirection.Ascending, target.Source!.Columns[0].SortDirection);

                // Move A to the end, then click it again where it now is.
                Drag(window, HeaderPoint(target, window, 0, 10), HeaderPoint(target, window, 2, 25));
                Assert.Equal(new[] { "B", "C", "A" }, ColumnNames(target));
                Layout(target);

                Click(window, HeaderPoint(target, window, 2, 10));
                Assert.Equal(ListSortDirection.Descending, target.Source.Columns[2].SortDirection);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void The_Expander_Column_Cannot_Be_Reordered()
            {
                var source = new HierarchicalTreeDataGridSource<Model>(new Avalonia.Collections.AvaloniaList<Model>())
                {
                    Columns =
                    {
                        new HierarchicalExpanderColumn<Model>(new TextColumn<Model, int>("ID", x => x.Id), _ => null),
                        new TextColumn<Model, int>("Other", x => x.Id),
                    },
                };
                var columns = (IReorderableColumns)source.Columns;

                Assert.False(columns.CanMove(0));
                Assert.True(columns.CanMove(1));
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Escape_Cancels_A_Header_Drag()
            {
                var (target, window) = CreateReorderTarget(withAdornerLayer: true);
                var layer = AdornerLayer.GetAdornerLayer(target)!;
                var header = Header(target, 0);
                var raised = 0;
                target.ColumnReordered += (_, _) => ++raised;

                // Drag column A's header over the right half of column C's header.
                var start = HeaderPoint(target, window, 0, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(HeaderPoint(target, window, 0, 20), RawInputModifiers.LeftMouseButton);
                window.MouseMove(HeaderPoint(target, window, 2, 25), RawInputModifiers.LeftMouseButton);

                Assert.Equal(3, target.ColumnReorderInsertIndex);
                Assert.Single(layer.Children.OfType<Canvas>());
                Assert.Contains(":dragging", header.Classes);
                Assert.True(header.IsPressed);

                window.KeyPress(Key.Escape, RawInputModifiers.LeftMouseButton, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.LeftMouseButton, PhysicalKey.Escape, null);

                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                Assert.Empty(layer.Children.OfType<Canvas>());
                Assert.DoesNotContain(":dragging", header.Classes);
                Assert.False(header.IsPressed);

                // Moving on does not start the drag again, and releasing over the header it
                // started on neither moves the column nor sorts.
                window.MouseMove(start, RawInputModifiers.LeftMouseButton);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                Assert.Empty(layer.Children.OfType<Canvas>());
                window.MouseUp(start, MouseButton.Left);

                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
                Assert.Equal(0, raised);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                AssertNotSorted(target);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void A_Drag_After_A_Cancelled_Drag_Reorders()
            {
                var (target, window) = CreateReorderTarget();
                var events = new List<TreeDataGridColumnReorderedEventArgs>();
                target.ColumnReordered += (_, e) => events.Add(e);

                var start = HeaderPoint(target, window, 0, 10);
                window.MouseDown(start, MouseButton.Left);
                window.MouseMove(HeaderPoint(target, window, 0, 20), RawInputModifiers.LeftMouseButton);
                window.MouseMove(HeaderPoint(target, window, 2, 25), RawInputModifiers.LeftMouseButton);
                window.KeyPress(Key.Escape, RawInputModifiers.LeftMouseButton, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.LeftMouseButton, PhysicalKey.Escape, null);
                window.MouseUp(start, MouseButton.Left);

                Drag(window, HeaderPoint(target, window, 0, 10), HeaderPoint(target, window, 2, 25));

                Assert.Equal(new[] { "B", "C", "A" }, ColumnNames(target));
                var e = Assert.Single(events);
                Assert.Equal(0, e.OldIndex);
                Assert.Equal(2, e.NewIndex);
                Assert.Equal(-1, target.ColumnReorderInsertIndex);
                AssertNotSorted(target);
                Assert.DoesNotContain(":dragging", Header(target, 2).Classes);

                // Escape after the drag has ended is not taken by the header.
                var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
                window.RaiseEvent(args);
                Assert.False(args.Handled);
            }

            [AvaloniaFact(Timeout = 10000)]
            public void Escape_Is_Handled_Only_While_A_Header_Is_Dragged()
            {
                var (target, window) = CreateReorderTarget();

                static bool RaiseEscape(TopLevel window)
                {
                    var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
                    window.RaiseEvent(args);
                    return args.Handled;
                }

                // No drag: nothing takes Escape.
                Assert.False(RaiseEscape(window));

                // Pressed but not yet moved far enough to start a drag.
                var start = HeaderPoint(target, window, 0, 10);
                window.MouseDown(start, MouseButton.Left);
                Assert.False(RaiseEscape(window));

                // Dragging: Escape is taken, and ends the drag.
                window.MouseMove(HeaderPoint(target, window, 0, 20), RawInputModifiers.LeftMouseButton);
                window.MouseMove(HeaderPoint(target, window, 2, 25), RawInputModifiers.LeftMouseButton);
                Assert.Equal(3, target.ColumnReorderInsertIndex);
                Assert.True(RaiseEscape(window));
                Assert.Equal(-1, target.ColumnReorderInsertIndex);

                // The drag is over: a second Escape is not taken.
                Assert.False(RaiseEscape(window));
                window.MouseUp(start, MouseButton.Left);
                Assert.False(RaiseEscape(window));
                Assert.Equal(new[] { "A", "B", "C" }, ColumnNames(target));
            }

            private static TreeDataGridColumnHeader Header(TreeDataGrid target, int columnIndex)
            {
                return target.ColumnHeadersPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridColumnHeader>()
                    .Single(h => h.IsVisible && h.ColumnIndex == columnIndex);
            }

            private static (TreeDataGrid, TopLevel) CreateReorderTarget(bool withAdornerLayer = false)
            {
                var (target, _) = CreateTarget(columns:
                [
                    new TextColumn<Model, int>("A", x => x.Id, width: new GridLength(30, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("B", x => x.Title, width: new GridLength(30, GridUnitType.Pixel)),
                    new TextColumn<Model, string?>("C", x => x.Title, width: new GridLength(30, GridUnitType.Pixel)),
                ], itemCount: 10, runLayout: false);
                var window = (TestWindow)TopLevel.GetTopLevel(target)!;

                if (withAdornerLayer)
                {
                    window.Content = null;
                    window.Content = new VisualLayerManager { Child = target };
                }

                window.Styles.Add(new Style(x => x.OfType<TreeDataGridColumnHeader>())
                {
                    Setters =
                    {
                        new Setter(TreeDataGridColumnHeader.TemplateProperty, ColumnHeaderTemplate()),
                        new Setter(TreeDataGridColumnHeader.HeightProperty, 20.0),
                    }
                });
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                // The test template gives the headers no height; give them room to be clicked.
                var headerScroll = target.GetVisualDescendants()
                    .OfType<ScrollViewer>()
                    .Single(x => x.Name == "PART_HeaderScrollViewer");
                headerScroll.Height = 20;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                return (target, window);
            }

            // A header template with a hit-testable background and a 5 pixel resize grip on the
            // right, like the themes' templates.
            private static IControlTemplate ColumnHeaderTemplate()
            {
                return new FuncControlTemplate<TreeDataGridColumnHeader>((x, ns) => new DockPanel
                {
                    Background = Brushes.Transparent,
                    Children =
                    {
                        new Thumb
                        {
                            Name = "PART_Resizer",
                            Width = 5,
                            Background = Brushes.Transparent,
                            [DockPanel.DockProperty] = Dock.Right,
                            [!Thumb.IsVisibleProperty] = x[!TreeDataGridColumnHeader.CanUserResizeProperty],
                            Template = new FuncControlTemplate<Thumb>((t, _) => new Border
                            {
                                [!Border.BackgroundProperty] = t[!Thumb.BackgroundProperty],
                            }),
                        }.RegisterInNameScope(ns),
                        new ContentPresenter
                        {
                            Name = "PART_ContentPresenter",
                            [!ContentPresenter.ContentProperty] = x[!TreeDataGridColumnHeader.HeaderProperty],
                        }.RegisterInNameScope(ns),
                    }
                });
            }

            private static Point HeaderPoint(TreeDataGrid target, TopLevel window, int columnIndex, double x)
            {
                var header = target.ColumnHeadersPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridColumnHeader>()
                    .Single(h => h.IsVisible && h.ColumnIndex == columnIndex);
                return header.TranslatePoint(new Point(x, 10), window)!.Value;
            }

            private static void Drag(TopLevel window, Point from, Point to)
            {
                window.MouseDown(from, MouseButton.Left);
                window.MouseMove(from + new Point(to.X > from.X ? 1 : -1, 0), RawInputModifiers.LeftMouseButton);
                window.MouseMove(to, RawInputModifiers.LeftMouseButton);
                window.MouseUp(to, MouseButton.Left);
            }

            private static void Click(TopLevel window, Point point)
            {
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
            }

            private static string[] ColumnNames(TreeDataGrid target) =>
                target.Source!.Columns.Select(x => (string)x.Header!).ToArray();

            private static string[] HeaderNames(TreeDataGrid target) =>
                target.ColumnHeadersPresenter!.GetVisualChildren()
                    .OfType<TreeDataGridColumnHeader>()
                    .Where(x => x.IsVisible && x.ColumnIndex >= 0)
                    .OrderBy(x => x.ColumnIndex)
                    .Select(x => (string)x.Header!)
                    .ToArray();

            private static void AssertNotSorted(TreeDataGrid target)
            {
                Assert.False(target.Source!.IsSorted);
                Assert.All(target.Source.Columns, x => Assert.Null(x.SortDirection));
            }
        }
    }
}
