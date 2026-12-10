using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Controls.Utils;
using Avalonia.VisualTree;

namespace Avalonia.Controls
{
    public class TreeDataGrid : TemplatedControl
    {
        public static readonly StyledProperty<bool> AutoDragDropRowsProperty =
            AvaloniaProperty.Register<TreeDataGrid, bool>(nameof(AutoDragDropRows));

        public static readonly StyledProperty<bool> CanUserReorderColumnsProperty =
            AvaloniaProperty.Register<TreeDataGrid, bool>(nameof(CanUserReorderColumns), true);

        public static readonly StyledProperty<bool> CanUserResizeColumnsProperty =
            AvaloniaProperty.Register<TreeDataGrid, bool>(nameof(CanUserResizeColumns), true);

        public static readonly StyledProperty<bool> CanUserSortColumnsProperty =
            AvaloniaProperty.Register<TreeDataGrid, bool>(nameof(CanUserSortColumns), true);

        public static readonly DirectProperty<TreeDataGrid, IColumns?> ColumnsProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGrid, IColumns?>(
                nameof(Columns),
                o => o.Columns);

        public static readonly DirectProperty<TreeDataGrid, TreeDataGridElementFactory> ElementFactoryProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGrid, TreeDataGridElementFactory>(
                nameof(ElementFactory),
                o => o.ElementFactory,
                (o, v) => o.ElementFactory = v);

        public static readonly DirectProperty<TreeDataGrid, IRows?> RowsProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGrid, IRows?>(
                nameof(Rows),
                o => o.Rows,
                (o, v) => o.Rows = v);

        public static readonly DirectProperty<TreeDataGrid, IScrollable?> ScrollProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGrid, IScrollable?>(
                nameof(Scroll),
                o => o.Scroll);

        public static readonly StyledProperty<bool> ShowColumnHeadersProperty =
            AvaloniaProperty.Register<TreeDataGrid, bool>(nameof(ShowColumnHeaders), true);

        public static readonly DirectProperty<TreeDataGrid, ITreeDataGridSource?> SourceProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGrid, ITreeDataGridSource?>(
                nameof(Source),
                o => o.Source,
                (o, v) => o.Source = v);

        public static readonly RoutedEvent<TreeDataGridColumnReorderedEventArgs> ColumnReorderedEvent =
            RoutedEvent.Register<TreeDataGrid, TreeDataGridColumnReorderedEventArgs>(
                nameof(ColumnReordered),
                RoutingStrategies.Bubble);

        public static readonly RoutedEvent<TreeDataGridRowDragStartedEventArgs> RowDragStartedEvent =
            RoutedEvent.Register<TreeDataGrid, TreeDataGridRowDragStartedEventArgs>(
                nameof(RowDragStarted),
                RoutingStrategies.Bubble);

        public static readonly RoutedEvent<TreeDataGridRowDragEventArgs> RowDragOverEvent =
            RoutedEvent.Register<TreeDataGrid, TreeDataGridRowDragEventArgs>(
                nameof(RowDragOver),
                RoutingStrategies.Bubble);

        public static readonly RoutedEvent<TreeDataGridRowDragEventArgs> RowDropEvent =
            RoutedEvent.Register<TreeDataGrid, TreeDataGridRowDragEventArgs>(
                nameof(RowDrop),
                RoutingStrategies.Bubble);

        private const double AutoScrollMargin = 60;
        private const int AutoScrollSpeed = 50;
        private TreeDataGridElementFactory? _elementFactory;
        private ITreeDataGridSource? _source;
        private IColumns? _columns;
        private IRows? _rows;
        private IScrollable? _scroll;
        private IScrollable? _headerScroll;
        private ITreeDataGridSelectionInteraction? _selection;
        private IColumn? _userSortColumn;
        private ListSortDirection _userSortDirection;
        private TreeDataGridCellEventArgs? _cellArgs;
        private TreeDataGridRowEventArgs? _rowArgs;
        private Canvas? _dragAdorner;
        private bool _hideDragAdorner;
        private DispatcherTimer? _autoScrollTimer;
        private bool _autoScrollDirection;
        private Canvas? _columnReorderAdorner;

        public TreeDataGrid()
        {
            AddHandler(TreeDataGridColumnHeader.ClickEvent, OnClick);
            AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        }

        static TreeDataGrid()
        {
            DragDrop.DragOverEvent.AddClassHandler<TreeDataGrid>((x, e) => x.OnDragOver(e));
            DragDrop.DragLeaveEvent.AddClassHandler<TreeDataGrid>((x, e) => x.OnDragLeave(e));
            DragDrop.DropEvent.AddClassHandler<TreeDataGrid>((x, e) => x.OnDrop(e));
        }

        public bool AutoDragDropRows
        {
            get => GetValue(AutoDragDropRowsProperty);
            set => SetValue(AutoDragDropRowsProperty, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the user can reorder columns by dragging their
        /// headers. The default is true.
        /// </summary>
        /// <remarks>
        /// Reordering moves the column in the source's column list (which must be a
        /// <see cref="ColumnList{TModel}"/>) and raises <see cref="ColumnReordered"/>. The
        /// expander column of a hierarchical source cannot be moved.
        /// </remarks>
        public bool CanUserReorderColumns
        {
            get => GetValue(CanUserReorderColumnsProperty);
            set => SetValue(CanUserReorderColumnsProperty, value);
        }

        public bool CanUserResizeColumns
        {
            get => GetValue(CanUserResizeColumnsProperty);
            set => SetValue(CanUserResizeColumnsProperty, value);
        }

        public bool CanUserSortColumns
        {
            get => GetValue(CanUserSortColumnsProperty);
            set => SetValue(CanUserSortColumnsProperty, value);
        }

        public IColumns? Columns
        {
            get => _columns;
            private set => SetAndRaise(ColumnsProperty, ref _columns, value);
        }

        public TreeDataGridElementFactory ElementFactory
        {
            get => _elementFactory ??= CreateDefaultElementFactory();
            set
            {
                _ = value ?? throw new ArgumentNullException(nameof(value));
                SetAndRaise(ElementFactoryProperty, ref _elementFactory!, value);
            }
        }

        public IRows? Rows
        {
            get => _rows;
            private set => SetAndRaise(RowsProperty, ref _rows, value);
        }

        public TreeDataGridColumnHeadersPresenter? ColumnHeadersPresenter { get; private set; }
        public TreeDataGridRowsPresenter? RowsPresenter { get; private set; }

        public IScrollable? Scroll
        {
            get => _scroll;
            private set => SetAndRaise(ScrollProperty, ref _scroll, value);
        }

        public bool ShowColumnHeaders
        {
            get => GetValue(ShowColumnHeadersProperty);
            set => SetValue(ShowColumnHeadersProperty, value);
        }

        public ITreeDataGridCellSelectionModel? ColumnSelection => Source?.Selection as ITreeDataGridCellSelectionModel;
        public ITreeDataGridRowSelectionModel? RowSelection => Source?.Selection as ITreeDataGridRowSelectionModel;

        public ITreeDataGridSource? Source
        {
            get => _source;
            set
            {
                if (_source != value)
                {
                    if (_source != null)
                    {
                        _source.PropertyChanged -= OnSourcePropertyChanged;
                        _source.Sorted -= OnSourceSorted;
                    }

                    var oldSource = _source;
                    _source = value;
                    Columns = _source?.Columns;
                    Rows = _source?.Rows;
                    SelectionInteraction = _source?.Selection as ITreeDataGridSelectionInteraction;

                    if (_source != null)
                    {
                        _source.PropertyChanged += OnSourcePropertyChanged;
                        _source.Sorted += OnSourceSorted;
                    }

                    RaisePropertyChanged(
                        SourceProperty,
                        oldSource,
                        _source);
                }
            }
        }

        internal ITreeDataGridSelectionInteraction? SelectionInteraction
        {
            get => _selection;
            set
            {
                if (_selection != value)
                {
                    if (_selection != null)
                        _selection.SelectionChanged -= OnSelectionInteractionChanged;
                    _selection = value;
                    if (_selection != null)
                        _selection.SelectionChanged += OnSelectionInteractionChanged;
                }
            }
        }

        public event EventHandler<TreeDataGridCellEventArgs>? CellClearing;
        public event EventHandler<TreeDataGridCellEventArgs>? CellPrepared;
        public event EventHandler<TreeDataGridCellEventArgs>? CellValueChanged;
        public event EventHandler<TreeDataGridRowEventArgs>? RowClearing;
        public event EventHandler<TreeDataGridRowEventArgs>? RowPrepared;

        /// <summary>
        /// Raised after the user has moved a column by dragging its header.
        /// </summary>
        public event EventHandler<TreeDataGridColumnReorderedEventArgs>? ColumnReordered
        {
            add => AddHandler(ColumnReorderedEvent, value!);
            remove => RemoveHandler(ColumnReorderedEvent, value!);
        }

        public event EventHandler<TreeDataGridRowDragStartedEventArgs>? RowDragStarted
        {
            add => AddHandler(RowDragStartedEvent, value!);
            remove => RemoveHandler(RowDragStartedEvent, value!);
        }

        public event EventHandler<TreeDataGridRowDragEventArgs>? RowDragOver
        {
            add => AddHandler(RowDragOverEvent, value!);
            remove => RemoveHandler(RowDragOverEvent, value!);
        }

        public event EventHandler<TreeDataGridRowDragEventArgs>? RowDrop
        {
            add => AddHandler(RowDropEvent, value!);
            remove => RemoveHandler(RowDropEvent, value!);
        }

        public event CancelEventHandler? SelectionChanging;

        public Control? TryGetCell(int columnIndex, int rowIndex)
        {
            if (TryGetRow(rowIndex) is TreeDataGridRow row &&
                row.TryGetCell(columnIndex) is Control cell)
            {
                return cell;
            }

            return null;
        }

        public TreeDataGridRow? TryGetRow(int rowIndex)
        {
            return RowsPresenter?.TryGetElement(rowIndex) as TreeDataGridRow;
        }

        public bool TryGetCell(Control? element, [NotNullWhen(true)] out TreeDataGridCell? result)
        {
            if (element.FindAncestorOfType<TreeDataGridCell>(true) is { } cell &&
                cell.ColumnIndex >= 0 &&
                cell.RowIndex >= 0)
            {
                result = cell;
                return true;
            }

            result = null;
            return false;
        }

        public bool TryGetRow(Control? element, [NotNullWhen(true)] out TreeDataGridRow? result)
        {
            if (element is TreeDataGridRow row && row.RowIndex >= 0)
            {
                result = row;
                return true;
            }

            do
            {
                result = element?.FindAncestorOfType<TreeDataGridRow>();
                if (result?.RowIndex >= 0)
                    break;
                element = result;
            } while (result is not null);

            return result is not null;
        }

        public bool TryGetRowModel<TModel>(Control element, [NotNullWhen(true)] out TModel? result)
            where TModel : notnull
        {
            if (Source is object &&
                TryGetRow(element, out var row) &&
                row.RowIndex < Source.Rows.Count &&
                Source.Rows[row.RowIndex] is IRow<TModel> rowWithModel)
            {
                result = rowWithModel.Model;
                return true;
            }

            result = default;
            return false;
        }

        public bool QueryCancelSelection()
        {
            if (SelectionChanging is null)
                return false;
            var e = new CancelEventArgs();
            SelectionChanging(this, e);
            return e.Cancel;
        }

        protected virtual TreeDataGridElementFactory CreateDefaultElementFactory() => new TreeDataGridElementFactory();

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
        {
            if (Scroll is ScrollViewer s && _headerScroll is ScrollViewer h)
            {
                s.ScrollChanged -= OnScrollChanged;
                h.ScrollChanged -= OnHeaderScrollChanged;
            }

            base.OnApplyTemplate(e);
            ColumnHeadersPresenter = e.NameScope.Find<TreeDataGridColumnHeadersPresenter>("PART_ColumnHeadersPresenter");
            RowsPresenter = e.NameScope.Find<TreeDataGridRowsPresenter>("PART_RowsPresenter");
            Scroll = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
            _headerScroll = e.NameScope.Find<ScrollViewer>("PART_HeaderScrollViewer");

            if (Scroll is ScrollViewer s1 && _headerScroll is ScrollViewer h1)
            {
                s1.ScrollChanged += OnScrollChanged;
                h1.ScrollChanged += OnHeaderScrollChanged;
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            StopDrag();
        }

        protected void OnPreviewKeyDown(object? o, KeyEventArgs e)
        {
            if (IsInEditingCell(e.Source))
                return;

            _selection?.OnPreviewKeyDown(this, e);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == AutoDragDropRowsProperty)
            {
                DragDrop.SetAllowDrop(this, change.GetNewValue<bool>());
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (IsInEditingCell(e.Source))
                return;

            _selection?.OnKeyDown(this, e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            _selection?.OnKeyUp(this, e);
        }

        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);

            if (e.Text is { Length: > 0 } && char.IsControl(e.Text[0]))
                return;

            if (IsInEditingCell(e.Source))
                return;

            _selection?.OnTextInput(this, e);
        }

        /// <summary>
        /// Whether <paramref name="source"/> is inside a cell being edited (its editor or a part of
        /// it): the keys and text typed there belong to the editor, so the selection's keyboard
        /// handling (the arrows, Page Up/Down, Home/End, Ctrl+A, the type-ahead) leaves them alone.
        /// </summary>
        private static bool IsInEditingCell(object? source)
        {
            return source is Visual visual && visual is not TreeDataGridCell &&
                visual.FindAncestorOfType<TreeDataGridCell>() is { IsEditing: true };
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            _selection?.OnPointerPressed(this, e);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            _selection?.OnPointerMoved(this, e);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            _selection?.OnPointerReleased(this, e);
        }

        internal void RaiseCellClearing(TreeDataGridCell cell, int columnIndex, int rowIndex)
        {
            if (CellClearing is not null)
            {
                _cellArgs ??= new TreeDataGridCellEventArgs();
                _cellArgs.Update(cell, columnIndex, rowIndex);
                CellClearing(this, _cellArgs);
                _cellArgs.Update(null, -1, -1);
            }
        }

        internal void RaiseCellPrepared(TreeDataGridCell cell, int columnIndex, int rowIndex)
        {
            if (CellPrepared is not null)
            {
                _cellArgs ??= new TreeDataGridCellEventArgs();
                _cellArgs.Update(cell, columnIndex, rowIndex);
                CellPrepared(this, _cellArgs);
                _cellArgs.Update(null, -1, -1);
            }
        }

        internal void RaiseCellValueChanged(TreeDataGridCell cell, int columnIndex, int rowIndex)
        {
            if (CellValueChanged is not null)
            {
                _cellArgs ??= new TreeDataGridCellEventArgs();
                _cellArgs.Update(cell, columnIndex, rowIndex);
                CellValueChanged(this, _cellArgs);
                _cellArgs.Update(null, -1, -1);
            }
        }

        internal void RaiseRowClearing(TreeDataGridRow row, int rowIndex)
        {
            if (RowClearing is not null)
            {
                _rowArgs ??= new TreeDataGridRowEventArgs();
                _rowArgs.Update(row, rowIndex);
                RowClearing(this, _rowArgs);
                _rowArgs.Update(null, -1);
            }
        }

        internal void RaiseRowPrepared(TreeDataGridRow row, int rowIndex)
        {
            if (RowPrepared is not null)
            {
                _rowArgs ??= new TreeDataGridRowEventArgs();
                _rowArgs.Update(row, rowIndex);
                RowPrepared(this, _rowArgs);
                _rowArgs.Update(null, -1);
            }
        }

        internal void RaiseRowDragStarted(PointerPressedEventArgs trigger)
        {
            if (_source is null || RowSelection is null)
                return;

            var allowedEffects = AutoDragDropRows && !_source.IsSorted ?
                DragDropEffects.Move :
                DragDropEffects.None;
            var route = BuildEventRoute(RowDragStartedEvent);

            if (route.HasHandlers)
            {
                var e = new TreeDataGridRowDragStartedEventArgs(RowSelection.SelectedItems!);
                e.AllowedEffects = allowedEffects;
                RaiseEvent(e);
                allowedEffects = e.AllowedEffects;
            }

            if (allowedEffects != DragDropEffects.None)
            {
                var info = new DragInfo(_source, RowSelection.SelectedIndexes.ToList());
                var data = new DataTransfer();
                data.Add(DataTransferItem.Create(DragInfo.DataFormat, info));

                // The drag source disposes the data transfer when the drag ends.
                _ = DragDrop.DoDragDropAsync(trigger, data, allowedEffects);
            }
        }

        private void OnClick(object? sender, RoutedEventArgs e)
        {
            if (_source is object &&
                e.Source is TreeDataGridColumnHeader columnHeader &&
                columnHeader.ColumnIndex >= 0 &&
                columnHeader.ColumnIndex < _source.Columns.Count &&
                CanUserSortColumns)
            {
                var column = _source.Columns[columnHeader.ColumnIndex];

                // Compare columns rather than header controls: headers are recycled, for example
                // when columns are reordered.
                if (_userSortColumn != column)
                {
                    _userSortColumn = column;
                    _userSortDirection = ListSortDirection.Ascending;
                }
                else
                {
                    _userSortDirection = _userSortDirection == ListSortDirection.Ascending ?
                        ListSortDirection.Descending : ListSortDirection.Ascending;
                }

                _source.SortBy(column, _userSortDirection);
            }
        }

        /// <summary>
        /// Gets the index in the column list before which a column being dragged by its header
        /// would be inserted, or -1 if no column header is being dragged.
        /// </summary>
        internal int ColumnReorderInsertIndex { get; private set; } = -1;

        internal bool CanReorderColumn(int columnIndex)
        {
            return CanUserReorderColumns &&
                _source?.Columns is IReorderableColumns columns &&
                columns.CanMove(columnIndex);
        }

        /// <summary>
        /// Updates the column reorder indicator while a column header is being dragged.
        /// </summary>
        /// <param name="x">The pointer's X position relative to the column headers presenter.</param>
        internal void UpdateColumnReorder(double x)
        {
            if (_source is null || ColumnHeadersPresenter is not { } presenter)
                return;

            var (insertIndex, insertX) = GetColumnInsertPosition(_source.Columns, x);
            ColumnReorderInsertIndex = insertIndex;

            var adorner = GetOrCreateColumnReorderAdorner();

            if (adorner is not null && presenter.TranslatePoint(new Point(insertX, 0), this) is { } p)
            {
                var line = (Rectangle)adorner.Children[0];
                Canvas.SetLeft(line, p.X - (line.Width / 2));
                Canvas.SetTop(line, 0);
                line.Height = Bounds.Height;
            }
        }

        /// <summary>
        /// Ends a column header drag, moving the column if it was dropped somewhere else.
        /// </summary>
        /// <param name="columnIndex">The index of the column being dragged.</param>
        /// <param name="x">The pointer's X position relative to the column headers presenter.</param>
        internal void CompleteColumnReorder(int columnIndex, double x)
        {
            CancelColumnReorder();

            if (_source?.Columns is not IReorderableColumns reorderable ||
                !CanReorderColumn(columnIndex))
                return;

            var columns = _source.Columns;
            var (insertIndex, _) = GetColumnInsertPosition(columns, x);
            var newIndex = insertIndex > columnIndex ? insertIndex - 1 : insertIndex;

            if (newIndex == columnIndex || newIndex < 0 || newIndex >= columns.Count)
                return;

            var column = columns[columnIndex];
            reorderable.Move(columnIndex, newIndex);
            RaiseEvent(new TreeDataGridColumnReorderedEventArgs(column, columnIndex, newIndex));
        }

        internal void CancelColumnReorder()
        {
            ColumnReorderInsertIndex = -1;

            if (_columnReorderAdorner?.Parent is AdornerLayer layer)
                layer.Children.Remove(_columnReorderAdorner);
            _columnReorderAdorner = null;
        }

        // Gets the index before which a column dropped at x is inserted (the column under x, or
        // the one after it if x is past its middle), and the X position of that boundary.
        private static (int index, double x) GetColumnInsertPosition(IColumns columns, double x)
        {
            var start = 0.0;

            for (var i = 0; i < columns.Count; ++i)
            {
                var column = columns[i];

                if (!column.IsVisible)
                    continue;

                var width = double.IsNaN(column.ActualWidth) ? 0 : column.ActualWidth;

                if (x < start + (width / 2))
                    return (i, start);

                start += width;
            }

            return (columns.Count, start);
        }

        private Canvas? GetOrCreateColumnReorderAdorner()
        {
            if (_columnReorderAdorner is not null)
                return _columnReorderAdorner;

            var adornerLayer = AdornerLayer.GetAdornerLayer(this);

            if (adornerLayer is null)
                return null;

            _columnReorderAdorner = new Canvas
            {
                Children =
                {
                    new Rectangle
                    {
                        Fill = TextElement.GetForeground(this),
                        Width = 2,
                    },
                },
                IsHitTestVisible = false,
            };

            adornerLayer.Children.Add(_columnReorderAdorner);
            AdornerLayer.SetAdornedElement(_columnReorderAdorner, this);
            return _columnReorderAdorner;
        }

        private Canvas? GetOrCreateDragAdorner()
        {
            _hideDragAdorner = false;

            if (_dragAdorner is not null)
                return _dragAdorner;

            var adornerLayer = AdornerLayer.GetAdornerLayer(this);

            if (adornerLayer is null)
                return null;

            _dragAdorner ??= new Canvas
            {
                Children =
                {
                    new Rectangle
                    {
                        Stroke = TextElement.GetForeground(this),
                        StrokeThickness = 2,
                    },
                },
                IsHitTestVisible = false,
            };

            adornerLayer.Children.Add(_dragAdorner);
            AdornerLayer.SetAdornedElement(_dragAdorner, this);
            return _dragAdorner;
        }

        private void ShowDragAdorner(TreeDataGridRow row, TreeDataGridRowDropPosition position)
        {
            if (position == TreeDataGridRowDropPosition.None ||
                row.TransformToVisual(this) is not { } transform)
            {
                HideDragAdorner();
                return;
            }

            var adorner = GetOrCreateDragAdorner();
            if (adorner is null)
                return;

            var rectangle = (Rectangle)adorner.Children[0];
            var rowBounds = new Rect(row.Bounds.Size).TransformToAABB(transform);

            Canvas.SetLeft(rectangle, rowBounds.Left);
            rectangle.Width = rowBounds.Width;

            switch (position)
            {
                case TreeDataGridRowDropPosition.Before:
                    Canvas.SetTop(rectangle, rowBounds.Top);
                    rectangle.Height = 0;
                    break;
                case TreeDataGridRowDropPosition.After:
                    Canvas.SetTop(rectangle, rowBounds.Bottom);
                    rectangle.Height = 0;
                    break;
                case TreeDataGridRowDropPosition.Inside:
                    Canvas.SetTop(rectangle, rowBounds.Top);
                    rectangle.Height = rowBounds.Height;
                    break;
            }
        }

        private void HideDragAdorner()
        {
            _hideDragAdorner = true;

            DispatcherTimer.RunOnce(() =>
            {
                if (_hideDragAdorner && _dragAdorner?.Parent is AdornerLayer layer)
                {
                    layer.Children.Remove(_dragAdorner);
                    _dragAdorner = null;
                }
            }, TimeSpan.FromMilliseconds(50));
        }

        private void StopDrag()
        {
            HideDragAdorner();
            _autoScrollTimer?.Stop();
        }

        private void AutoScroll(bool direction)
        {
            if (_autoScrollTimer is null)
            {
                _autoScrollTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(AutoScrollSpeed),
                };
                _autoScrollTimer.Tick += OnAutoScrollTick;
            }

            _autoScrollDirection = direction;

            if (!_autoScrollTimer.IsEnabled)
                OnAutoScrollTick(null, EventArgs.Empty);

            _autoScrollTimer.Start();
        }

        [MemberNotNullWhen(true, nameof(_source))]
        private bool CalculateAutoDragDrop(
            TreeDataGridRow? targetRow,
            DragEventArgs e,
            [NotNullWhen(true)] out DragInfo? data,
            out TreeDataGridRowDropPosition position)
        {
            if (!AutoDragDropRows ||
                e.DataTransfer.TryGetValue(DragInfo.DataFormat) is not DragInfo di ||
                _source is null ||
                _source.IsSorted ||
                targetRow is null ||
                di.Source != _source)
            {
                data = null;
                position = TreeDataGridRowDropPosition.None;
                return false;
            }

            var targetIndex = _source.Rows.RowIndexToModelIndex(targetRow.RowIndex);
            position = GetDropPosition(_source, e, targetRow);

            // We can't drop rows into themselves or their descendents.
            foreach (var sourceIndex in di.Indexes)
            {
                if (sourceIndex.IsAncestorOf(targetIndex) ||
                    (sourceIndex == targetIndex && position == TreeDataGridRowDropPosition.Inside))
                {
                    data = null;
                    position = TreeDataGridRowDropPosition.None;
                    return false;
                }
            }

            data = di;
            return true;
        }

        private void OnDragOver(DragEventArgs e)
        {
            if (!TryGetRow(e.Source as Control, out var row))
            {
                e.DragEffects = DragDropEffects.None;
            }

            if (!CalculateAutoDragDrop(row, e, out _, out var adorner))
                e.DragEffects = DragDropEffects.None;

            var route = BuildEventRoute(RowDragOverEvent);

            if (route.HasHandlers)
            {
                var ev = new TreeDataGridRowDragEventArgs(RowDragOverEvent, row, e);
                ev.Position = adorner;
                RaiseEvent(ev);
                adorner = ev.Position;
            }

            if (row != null)
            {
                ShowDragAdorner(row, adorner);
            }

            if (Scroll is ScrollViewer scroller)
            {
                var rowsPosition = e.GetPosition(scroller);

                if (rowsPosition.Y < AutoScrollMargin)
                    AutoScroll(false);
                else if (rowsPosition.Y > Bounds.Height - AutoScrollMargin)
                    AutoScroll(true);
                else
                    _autoScrollTimer?.Stop();
            }
        }

        private void OnDragLeave(RoutedEventArgs e)
        {
            StopDrag();
        }

        private void OnDrop(DragEventArgs e)
        {
            StopDrag();

            TryGetRow(e.Source as Control, out var row);

            var autoDrop = CalculateAutoDragDrop(row, e, out var data, out var position);
            var route = BuildEventRoute(RowDropEvent);

            if (route.HasHandlers)
            {
                var ev = new TreeDataGridRowDragEventArgs(RowDropEvent, row, e);
                ev.Position = position;
                RaiseEvent(ev);

                if (ev.Handled || e.DragEffects != DragDropEffects.Move)
                    return;

                position = ev.Position;
            }

            if (autoDrop &&
                _source is not null &&
                row is not null &&
                position != TreeDataGridRowDropPosition.None)
            {
                var targetIndex = _source.Rows.RowIndexToModelIndex(row.RowIndex);
                _source.DragDropRows(_source, data!.Indexes, targetIndex, position, e.DragEffects);
            }
        }

        private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
        {
            if (Scroll is not null && _headerScroll is not null && !MathUtilities.IsZero(e.OffsetDelta.X))
                _headerScroll.Offset = _headerScroll.Offset.WithX(Scroll.Offset.X);
        }

        private void OnHeaderScrollChanged(object? sender, ScrollChangedEventArgs e)
        {
            if (Scroll is not null && _headerScroll is not null && !MathUtilities.IsZero(e.OffsetDelta.X))
                Scroll.Offset = Scroll.Offset.WithX(_headerScroll.Offset.X);
        }

        private void OnAutoScrollTick(object? sender, EventArgs e)
        {
            if (Scroll is ScrollViewer scroll)
            {
                if (!_autoScrollDirection)
                    scroll.LineUp();
                else
                    scroll.LineDown();
            }
        }

        private void OnSelectionInteractionChanged(object? sender, EventArgs e)
        {
            RowsPresenter?.UpdateSelection(SelectionInteraction);
        }

        private void OnSourcePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ITreeDataGridSource.Selection))
            {
                SelectionInteraction = Source?.Selection as ITreeDataGridSelectionInteraction;
                RowsPresenter?.UpdateSelection(SelectionInteraction);
            }
        }

        private void OnSourceSorted()
        {
            RowsPresenter?.RecycleAllElements();
            RowsPresenter?.InvalidateMeasure();
        }

        private static TreeDataGridRowDropPosition GetDropPosition(
            ITreeDataGridSource source,
            DragEventArgs e,
            TreeDataGridRow row)
        {
            var rowY = e.GetPosition(row).Y / row.Bounds.Height;

            if (source.IsHierarchical)
            {
                if (rowY < 0.33)
                    return TreeDataGridRowDropPosition.Before;
                else if (rowY > 0.66)
                    return TreeDataGridRowDropPosition.After;
                else
                    return TreeDataGridRowDropPosition.Inside;
            }
            else
            {
                if (rowY < 0.5)
                    return TreeDataGridRowDropPosition.Before;
                else
                    return TreeDataGridRowDropPosition.After;
            }
        }
    }
}
