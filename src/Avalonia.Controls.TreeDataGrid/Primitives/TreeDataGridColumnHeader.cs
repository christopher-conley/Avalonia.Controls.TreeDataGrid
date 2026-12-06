using System;
using System.ComponentModel;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Utils;
using Avalonia.VisualTree;

namespace Avalonia.Controls.Primitives
{
    public class TreeDataGridColumnHeader : Button
    {
        public static readonly DirectProperty<TreeDataGridColumnHeader, bool> CanUserResizeProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGridColumnHeader, bool>(
                nameof(CanUserResize),
                x => x.CanUserResize);

        public static readonly DirectProperty<TreeDataGridColumnHeader, object?> HeaderProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGridColumnHeader, object?>(
                nameof(Header),
                o => o.Header);

        public static readonly DirectProperty<TreeDataGridColumnHeader, ListSortDirection?> SortDirectionProperty =
            AvaloniaProperty.RegisterDirect<TreeDataGridColumnHeader, ListSortDirection?>(
                nameof(SortDirection),
                o => o.SortDirection);

        private bool _canUserResize;
        private IColumns? _columns;
        private object? _header;
        private IColumn? _model;
        private ListSortDirection? _sortDirection;
        private TreeDataGrid? _owner;
        private Thumb? _resizer;
        private Point? _reorderPressPoint;
        private bool _isReordering;
        private IPointer? _reorderPointer;
        private TopLevel? _reorderTopLevel;

        public bool CanUserResize
        {
            get => _canUserResize;
            private set => SetAndRaise(CanUserResizeProperty, ref _canUserResize, value);
        }

        public int ColumnIndex { get; private set; }

        public object? Header
        {
            get => _header;
            private set => SetAndRaise(HeaderProperty, ref _header, value);
        }

        public ListSortDirection? SortDirection
        {
            get => _sortDirection;
            private set => SetAndRaise(SortDirectionProperty, ref _sortDirection, value);
        }

        public void Realize(IColumns columns, int columnIndex)
        {
            if (_model is object)
                throw new InvalidOperationException("Column header is already realized.");

            _columns = columns;
            _model = columns[columnIndex];
            ColumnIndex = columnIndex;
            UpdatePropertiesFromModel();

            if (_model is INotifyPropertyChanged newInpc)
                newInpc.PropertyChanged += OnModelPropertyChanged;
        }

        public void UpdateColumnIndex(int columnIndex)
        {
            ColumnIndex = columnIndex;
        }

        public void Unrealize()
        {
            EndReorder();

            if (_model is INotifyPropertyChanged oldInpc)
                oldInpc.PropertyChanged -= OnModelPropertyChanged;

            _columns = null;
            _model = null;
            ColumnIndex = -1;
            UpdatePropertiesFromModel();
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
        {
            base.OnApplyTemplate(e);

            _resizer = e.NameScope.Find<Thumb>("PART_Resizer");

            if (_resizer is not null)
            {
                _resizer.DragDelta += ResizerDragDelta;
                _resizer.DoubleTapped += ResizerDoubleTapped;
            }
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);

            EndReorder();

            if (_owner is not { } owner ||
                owner.ColumnHeadersPresenter is not { } presenter ||
                !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
                IsInResizer(e.Source as Visual) ||
                !owner.CanReorderColumn(ColumnIndex))
                return;

            _reorderPressPoint = e.GetPosition(presenter);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);

            if (_reorderPressPoint is not { } start ||
                _owner?.ColumnHeadersPresenter is not { } presenter)
                return;

            var position = e.GetPosition(presenter);

            if (!_isReordering)
            {
                // The drag starts once the pointer has moved sideways past the platform's drag
                // threshold.
                var threshold = (this.GetPlatformSettings()?.GetTapSize(e.Pointer.Type).Width ?? 8) / 2;

                if (Math.Abs(position.X - start.X) <= threshold)
                    return;

                _isReordering = true;
                _reorderPointer = e.Pointer;
                PseudoClasses.Set(":dragging", true);

                // The header may not have focus during the drag, so Escape is listened for on the
                // top level, before anything else sees it, until the drag ends.
                _reorderTopLevel = TopLevel.GetTopLevel(this);
                _reorderTopLevel?.AddHandler(KeyDownEvent, OnReorderKeyDown, RoutingStrategies.Tunnel);
            }

            _owner.UpdateColumnReorder(position.X);
            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            if (_isReordering && _owner is { } owner && owner.ColumnHeadersPresenter is { } presenter)
            {
                var x = e.GetPosition(presenter).X;
                var columnIndex = ColumnIndex;

                EndReorder();

                // The release is not passed on to the button, so it is not a click and does not
                // sort; releasing the capture un-presses the button.
                e.Pointer.Capture(null);
                e.Handled = true;
                owner.CompleteColumnReorder(columnIndex, x);
                return;
            }

            EndReorder();
            base.OnPointerReleased(e);
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            EndReorder();
            base.OnPointerCaptureLost(e);
        }

        // A press on the resize grip is handled by the grip and does not start a reorder.
        private bool IsInResizer(Visual? source)
        {
            return _resizer is not null && source is not null &&
                (source == _resizer || _resizer.IsVisualAncestorOf(source));
        }

        private void EndReorder()
        {
            if (_isReordering)
            {
                _isReordering = false;
                PseudoClasses.Set(":dragging", false);
                _owner?.CancelColumnReorder();
            }

            _reorderTopLevel?.RemoveHandler(KeyDownEvent, OnReorderKeyDown);
            _reorderTopLevel = null;
            _reorderPointer = null;
            _reorderPressPoint = null;
        }

        // Escape during a drag cancels it: no column moves, and releasing the capture un-presses
        // the button so that the release that follows does not sort.
        private void OnReorderKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || !_isReordering)
                return;

            var pointer = _reorderPointer;

            EndReorder();
            pointer?.Capture(null);
            e.Handled = true;
        }

        private void ResizerDoubleTapped(object? sender, Interactivity.RoutedEventArgs e)
        {
            _columns?.SetColumnWidth(ColumnIndex, GridLength.Auto);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var result = base.MeasureOverride(availableSize);

            // HACKFIX for #83. Seems that cells are getting truncated at times due to DPI scaling.
            // New text stack in Avalonia 11.0 should fix this but until then a hack to add a pixel
            // to cell size seems to fix it.
            result = result.Inflate(new Thickness(1, 0));

            return result;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == CanUserResizeProperty)
            {
                PseudoClasses.Set(":resizable", change.GetNewValue<bool>());
            }
            else if (change.Property == DataContextProperty)
            {
                var oldModel = change.GetOldValue<object?>() as IColumn;
                var newModel = change.GetNewValue<object?>() as IColumn;

                if (oldModel is INotifyPropertyChanged oldInpc)
                    oldInpc.PropertyChanged -= OnModelPropertyChanged;
                if (newModel is INotifyPropertyChanged newInpc)
                    newInpc.PropertyChanged += OnModelPropertyChanged;

                UpdatePropertiesFromModel();
            }
            else if (change.Property == ParentProperty)
            {
                if (_owner is not null)
                    _owner.PropertyChanged -= OnOwnerPropertyChanged;
                _owner = change.GetNewValue<StyledElement>()?.TemplatedParent as TreeDataGrid;
                if (_owner is not null)
                    _owner.PropertyChanged += OnOwnerPropertyChanged;
                UpdatePropertiesFromModel();
            }

            base.OnPropertyChanged(change);
        }

        private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IColumn.CanUserResize) ||
                e.PropertyName == nameof(IColumn.Header) ||
                e.PropertyName == nameof(IColumn.SortDirection))
                UpdatePropertiesFromModel();
        }

        private void OnOwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (_owner is null)
                return;
            if (e.Property == TreeDataGrid.CanUserResizeColumnsProperty)
                CanUserResize = _model?.CanUserResize ?? _owner.CanUserResizeColumns;
        }

        private void ResizerDragDelta(object? sender, VectorEventArgs e)
        {
            if (_columns is null || _model is null || MathUtilities.IsZero(e.Vector.X))
                return;

            var pixelWidth = _model.Width.IsAbsolute ? _model.Width.Value : Bounds.Width;

            if (double.IsNaN(pixelWidth) || double.IsInfinity(pixelWidth) || pixelWidth + e.Vector.X < 0)
                return;

            var width = new GridLength(pixelWidth + e.Vector.X, GridUnitType.Pixel);
            _columns.SetColumnWidth(ColumnIndex, width);
        }

        private void UpdatePropertiesFromModel()
        {
            CanUserResize = _model?.CanUserResize ?? _owner?.CanUserResizeColumns ?? false;
            Header = _model?.Header;
            SortDirection = _model?.SortDirection;
        }
    }
}
