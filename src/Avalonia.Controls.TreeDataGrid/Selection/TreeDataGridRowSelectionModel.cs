using System;
using System.Collections;
using System.Collections.Generic;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;

namespace Avalonia.Controls.Selection
{
    public class TreeDataGridRowSelectionModel<TModel> : TreeSelectionModelBase<TModel>,
        ITreeDataGridRowSelectionModel<TModel>,
        ITreeDataGridSelectionInteraction
        where TModel : class
    {
        private static readonly Point s_InvalidPoint = new(double.NegativeInfinity, double.NegativeInfinity);
        private readonly ITreeDataGridSource<TModel> _source;
        private EventHandler? _viewSelectionChanged;
        private Point _pressedPoint = s_InvalidPoint;
        private bool _raiseViewSelectionChanged;
        private int _lastCharPressedTime;
        private string _typedWord = "";

        public TreeDataGridRowSelectionModel(ITreeDataGridSource<TModel> source)
            : base(source.Items)
        {
            _source = source;
            SelectionChanged += (s, e) =>
            {
                if (!IsSourceCollectionChanging)
                    _viewSelectionChanged?.Invoke(this, e);
                else
                    _raiseViewSelectionChanged = true;
            };
        }

        event EventHandler? ITreeDataGridSelectionInteraction.SelectionChanged
        {
            add => _viewSelectionChanged += value;
            remove => _viewSelectionChanged -= value;
        }

        IEnumerable? ITreeDataGridSelection.Source
        {
            get => Source;
            set => Source = value;
        }

        bool ITreeDataGridSelectionInteraction.IsRowSelected(IRow rowModel)
        {
            if (rowModel is IModelIndexableRow indexable)
                return IsSelected(indexable.ModelIndexPath);
            return false;
        }

        bool ITreeDataGridSelectionInteraction.IsRowSelected(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < _source.Rows.Count)
            {
                if (_source.Rows[rowIndex] is IModelIndexableRow indexable)
                    return IsSelected(indexable.ModelIndexPath);
            }

            return false;
        }

        void ITreeDataGridSelectionInteraction.OnKeyDown(TreeDataGrid sender, KeyEventArgs e)
        {
            if (sender.RowsPresenter is null)
                return;

            if (!e.Handled && IsSelectAllGesture(sender, e))
            {
                if (!SingleSelect && _source.Rows.Count > 0 && !sender.QueryCancelSelection())
                {
                    SelectAll();
                    e.Handled = true;
                }

                return;
            }

            if (!e.Handled)
            {
                var direction = e.Key.ToNavigationDirection();
                var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
                var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

                // Ctrl+Home and Ctrl+End go to the first and last row, as Home and End do.
                var firstOrLast = direction is NavigationDirection.First or NavigationDirection.Last;

                if (direction.HasValue)
                {
                    var anchorRowIndex = _source.Rows.ModelIndexToRowIndex(AnchorIndex);

                    sender.RowsPresenter.BringIntoView(anchorRowIndex);

                    var anchor = sender.TryGetRow(anchorRowIndex);

                    if (anchor is not null && !ctrl)
                    {
                        e.Handled = TryKeyExpandCollapse(sender, direction.Value, anchor);
                    }

                    if (!e.Handled && (!ctrl || shift || firstOrLast))
                    {
                        e.Handled = MoveSelection(sender, direction.Value, shift, ctrl && shift && !SingleSelect, anchor);
                    }

                    if (!e.Handled && direction == NavigationDirection.Left
                        && anchor?.Rows is HierarchicalRows<TModel> hierarchicalRows && anchorRowIndex > 0)
                    {
                        var newIndex = hierarchicalRows.GetParentRowIndex(AnchorIndex);
                        UpdateSelection(sender, newIndex, true);
                        FocusRow(sender, sender.RowsPresenter.BringIntoView(newIndex));
                    }

                    if (!e.Handled && direction == NavigationDirection.Right
                       && anchor?.Rows is HierarchicalRows<TModel> hierarchicalRows2 && hierarchicalRows2[anchorRowIndex].IsExpanded)
                    {
                        var newIndex = anchorRowIndex + 1;
                        UpdateSelection(sender, newIndex, true);
                        sender.RowsPresenter.BringIntoView(newIndex);
                    }
                }
            }
        }

        /// <summary>
        /// Selects every row.
        /// </summary>
        /// <remarks>
        /// Has no effect when <see cref="TreeSelectionModelBase{T}.SingleSelect"/> is true. With a
        /// flat source every item is selected; with a hierarchical source every row currently shown
        /// (the root items and the children of expanded rows) is selected, and the selection of the
        /// children of collapsed rows is kept as it is.
        /// </remarks>
        public void SelectAll()
        {
            if (SingleSelect)
                return;

            var rows = _source.Rows;
            var rowCount = rows.Count;

            if (rowCount == 0)
                return;

            using var update = BatchUpdate();

            if (_source is not HierarchicalTreeDataGridSource<TModel>)
            {
                // A flat source shows every item as a row, so (whatever the sort order) the rows are
                // the root items 0 to Count - 1.
                SelectRange(default, 0, rowCount - 1);
                return;
            }

            // Collect the shown rows into ranges of siblings: each run of consecutive sibling
            // indexes is selected as one range.
            var parent = default(IndexPath);
            var begin = -1;
            var end = -1;

            for (var i = 0; i < rowCount; ++i)
            {
                var modelIndex = rows.RowIndexToModelIndex(i);

                if (modelIndex == default)
                    continue;

                var itemParent = modelIndex[..^1];
                var itemIndex = modelIndex[^1];

                if (begin >= 0 && itemIndex == end + 1 && itemParent == parent)
                {
                    end = itemIndex;
                    continue;
                }

                if (begin >= 0)
                    SelectRange(parent, begin, end);

                parent = itemParent;
                begin = end = itemIndex;
            }

            if (begin >= 0)
                SelectRange(parent, begin, end);
        }

        /// <summary>
        /// Selects the rows from one row index to another, both included.
        /// </summary>
        /// <param name="fromRowIndex">The row index the selection starts from.</param>
        /// <param name="toRowIndex">The row index the selection extends to.</param>
        /// <remarks>
        /// The rows are recorded as ranges of sibling items rather than one by one, so selecting many
        /// rows costs about as much as selecting one. The result is the same as selecting each row in
        /// turn from <paramref name="fromRowIndex"/> to <paramref name="toRowIndex"/>: the rows shown
        /// (in display order, whatever the sort order) are selected, the anchor index is set to the
        /// item of <paramref name="toRowIndex"/>, and the selected index, if it is not already set, to
        /// the item of <paramref name="fromRowIndex"/>. In single selection mode each row is selected
        /// in turn, which leaves the last one selected.
        /// </remarks>
        internal void SelectRows(int fromRowIndex, int toRowIndex)
        {
            var rows = _source.Rows;
            using var update = BatchUpdate();

            if (SingleSelect)
            {
                var step = fromRowIndex <= toRowIndex ? 1 : -1;

                for (var i = fromRowIndex; ; i += step)
                {
                    Select(rows.RowIndexToModelIndex(i));
                    if (i == toRowIndex)
                        break;
                }

                return;
            }

            // Row indexes outside the rows select nothing, as selecting them one by one would.
            var first = Math.Max(Math.Min(fromRowIndex, toRowIndex), 0);
            var last = Math.Min(Math.Max(fromRowIndex, toRowIndex), rows.Count - 1);

            if (first > last)
                return;

            fromRowIndex = Math.Clamp(fromRowIndex, first, last);
            toRowIndex = Math.Clamp(toRowIndex, first, last);

            var setSelectedIndex = update.Operation.SelectedIndex == default;

            if (_source is not HierarchicalTreeDataGridSource<TModel> && !_source.IsSorted)
            {
                // An unsorted flat source shows item n as row n.
                SelectRange(default, first, last);
            }
            else
            {
                // Rows that are next to each other need not be consecutive items: a sorted source
                // shows the items in another order and a hierarchical one interleaves the children
                // of different parents. Collect the items of the rows by parent, then select each
                // run of consecutive sibling indexes as one range.
                var siblingsByParent = new Dictionary<IndexPath, List<int>>();
                var parent = default(IndexPath);
                List<int>? siblings = null;

                for (var i = first; i <= last; ++i)
                {
                    var modelIndex = rows.RowIndexToModelIndex(i);

                    if (modelIndex == default)
                        continue;

                    var itemParent = modelIndex[..^1];

                    if (siblings is null || itemParent != parent)
                    {
                        if (!siblingsByParent.TryGetValue(itemParent, out siblings))
                        {
                            siblings = new List<int>();
                            siblingsByParent.Add(itemParent, siblings);
                        }

                        parent = itemParent;
                    }

                    siblings.Add(modelIndex[^1]);
                }

                foreach (var entry in siblingsByParent)
                {
                    var indexes = entry.Value;
                    indexes.Sort();

                    var begin = indexes[0];
                    var end = begin;

                    for (var i = 1; i < indexes.Count; ++i)
                    {
                        var index = indexes[i];

                        if (index > end + 1)
                        {
                            SelectRange(entry.Key, begin, end);
                            begin = index;
                        }

                        end = index;
                    }

                    SelectRange(entry.Key, begin, end);
                }
            }

            var o = update.Operation;
            var fromModelIndex = rows.RowIndexToModelIndex(fromRowIndex);
            var toModelIndex = rows.RowIndexToModelIndex(toRowIndex);

            if (setSelectedIndex && fromModelIndex != default)
                o.SelectedIndex = fromModelIndex;
            if (toModelIndex != default)
                o.AnchorIndex = toModelIndex;
        }

        protected void HandleTextInput(string? text, TreeDataGrid treeDataGrid, int selectedRowIndex)
        {
            if (text != null && treeDataGrid.Columns != null)
            {
                var typedChar = text.ToUpper()[0];

                int now = Environment.TickCount;
                int time = 0;
                if (_lastCharPressedTime > 0)
                {
                    time = now - _lastCharPressedTime;
                }

                string candidatePattern;
                if (time < 500)
                {
                    if (_typedWord.Length == 1 && typedChar == _typedWord[0])
                    {
                        candidatePattern = _typedWord;
                    }
                    else
                    {
                        candidatePattern = _typedWord + typedChar;
                    }
                }
                else
                {
                    candidatePattern = typedChar.ToString();
                }
                foreach (var column in treeDataGrid.Columns)
                {
                    if (column is ITextSearchableColumn<TModel> textSearchableColumn && textSearchableColumn.IsTextSearchEnabled)
                    {
                        Search(treeDataGrid, candidatePattern, selectedRowIndex, textSearchableColumn);
                    }
                    else if (column is HierarchicalExpanderColumn<TModel> hierarchicalColumn &&
                        hierarchicalColumn.Inner is ITextSearchableColumn<TModel> textSearchableColumn2 &&
                        textSearchableColumn2.IsTextSearchEnabled)
                    {
                        Search(treeDataGrid, candidatePattern, selectedRowIndex, textSearchableColumn2);
                    }

                }
                _lastCharPressedTime = now;
            }
        }

        private void Search(TreeDataGrid treeDataGrid, string candidatePattern, int selectedRowIndex, ITextSearchableColumn<TModel> column)
        {
            var found = false;
            for (int i = candidatePattern.Length == 1 ? selectedRowIndex + 1 : selectedRowIndex; i <= _source.Rows.Count - 1; i++)
            {
                found = SearchAndSelectRow(treeDataGrid, candidatePattern, i, (TModel?)_source.Rows[i].Model, column.SelectValue);
                if (found)
                {
                    break;
                }
            }
            if (!found)
            {
                for (int i = 0; i <= selectedRowIndex; i++)
                {
                    found = SearchAndSelectRow(treeDataGrid, candidatePattern, i, (TModel?)_source.Rows[i].Model, column.SelectValue);
                    if (found)
                    {
                        break;
                    }
                }
            }
        }

        void ITreeDataGridSelectionInteraction.OnPreviewKeyDown(TreeDataGrid sender, KeyEventArgs e)
        {

            static bool IsRowFullyVisibleToUser(TreeDataGridRow row)
            {
                var scrollContentPresenter = row.FindAncestorOfType<ScrollContentPresenter>();
                if (scrollContentPresenter != null)
                {
                    var transform = row.TransformToVisual(scrollContentPresenter);
                    if (transform != null)
                    {
                        var transformedBounds = new Rect(row.Bounds.Size).TransformToAABB((Matrix)transform);
                        if (scrollContentPresenter.Bounds.Contains(transformedBounds.TopLeft) && scrollContentPresenter.Bounds.Contains(transformedBounds.BottomRight))
                        {
                            return true;
                        }
                    }
                }
                return false;

            }

            static bool GetRowIndexIfFullyVisible(Control? control, out int index)
            {
                if (control is TreeDataGridRow row &&
                    IsRowFullyVisibleToUser(row))
                {
                    index = row.RowIndex;
                    return true;
                }
                index = -1;
                return false;
            }

            // Shift+PageUp and Shift+PageDown extend the selection from the range anchor, as
            // Shift and the arrow keys do, and Ctrl+Shift adds that range to the selection. (The
            // add is passed as the toggle modifier, so only when a range is possible: a toggle on
            // its own would deselect the row in single selection mode.)
            var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            var addRange = shift && !SingleSelect && e.KeyModifiers.HasFlag(KeyModifiers.Control);

            void UpdateSelectionAndBringIntoView(int newIndex)
            {
                UpdateSelection(sender, newIndex, true, rangeModifier: shift, toggleModifier: addRange);
                FocusRow(sender, sender.RowsPresenter?.BringIntoView(newIndex));
                e.Handled = true;
            }

            if ((e.Key == Key.PageDown || e.Key == Key.PageUp) && sender.RowsPresenter?.Items != null)
            {
                var children = sender.RowsPresenter.RealizedElements;
                var childrenCount = children.Count;
                if (childrenCount > 0)
                {
                    var newIndex = 0;
                    var isIndexSet = false;
                    // A range moves its far end (the anchor index), which is the row with focus;
                    // the selected index stays at the row the range started from.
                    int selectedIndex = sender.Rows!.ModelIndexToRowIndex(
                        shift && !SingleSelect ? AnchorIndex : SelectedIndex);
                    if (e.Key == Key.PageDown)
                    {
                        for (int i = childrenCount - 1; i >= 0; i--)
                        {
                            if (GetRowIndexIfFullyVisible(children[i], out var index))
                            {
                                newIndex = index;
                                isIndexSet = true;
                                break;
                            }
                        }
                        if (isIndexSet &&
                            selectedIndex != newIndex &&
                            sender.TryGetRow(selectedIndex) is TreeDataGridRow row &&
                            IsRowFullyVisibleToUser(row))
                        {
                            UpdateSelectionAndBringIntoView(newIndex);
                            return;
                        }
                        else if (childrenCount + selectedIndex - 1 <= sender.RowsPresenter.Items.Count)
                        {
                            newIndex = childrenCount + selectedIndex - 2;
                        }
                        else
                        {
                            newIndex = sender.RowsPresenter.Items.Count - 1;
                        }
                    }
                    else if (e.Key == Key.PageUp)
                    {
                        for (int i = 0; i <= childrenCount - 1; i++)
                        {
                            if (GetRowIndexIfFullyVisible(children[i], out var index))
                            {
                                newIndex = index;
                                isIndexSet = true;
                                break;
                            }
                        }
                        if (isIndexSet &&
                            selectedIndex != newIndex &&
                            sender.TryGetRow(selectedIndex) is TreeDataGridRow row &&
                            IsRowFullyVisibleToUser(row))
                        {
                            UpdateSelectionAndBringIntoView(newIndex);
                            return;
                        }
                        else if (isIndexSet && selectedIndex - childrenCount + 2 > 0)
                        {
                            newIndex = selectedIndex - childrenCount + 2;
                        }
                        else
                        {
                            newIndex = 0;
                        }
                    }
                    UpdateSelectionAndBringIntoView(newIndex);
                }
            }
        }

        private bool SearchAndSelectRow(TreeDataGrid treeDataGrid,
            string candidatePattern, int newIndex, TModel? model, Func<TModel, string?>? valueSelector)
        {
            if (valueSelector != null && model != null)
            {
                var value = valueSelector(model);
                if (value != null && value.ToUpper().StartsWith(candidatePattern))
                {
                    UpdateSelection(treeDataGrid, newIndex, true);
                    treeDataGrid.RowsPresenter?.BringIntoView(newIndex);
                    _typedWord = candidatePattern;
                    return true;
                }
            }
            return false;
        }

        void ITreeDataGridSelectionInteraction.OnPointerPressed(TreeDataGrid sender, PointerPressedEventArgs e)
        {
            // Select a row on pointer pressed if:
            //
            // - It's a mouse click, not touch: we don't want to select on touch scroll gesture start
            // - It's a pen secondary button press, we don't want to select on primary button scroll gesture start
            // - The row isn't already selected: we don't want to deselect an existing multiple selection
            //   if the user is trying to drag multiple rows
            //
            // Otherwise select on pointer release.
            var pointerSupportSelectionOnPress = e.Pointer.Type switch
            {
                PointerType.Mouse => true,
                PointerType.Pen => e.GetCurrentPoint(null).Properties.IsRightButtonPressed,
                _ => false
            };
            if (!e.Handled &&
                pointerSupportSelectionOnPress &&
                e.Source is Control source &&
                sender.TryGetRow(source, out var row) &&
                _source.Rows.RowIndexToModelIndex(row.RowIndex) is { } modelIndex &&
                !IsSelected(modelIndex))
            {
                PointerSelect(sender, row, e);
                _pressedPoint = s_InvalidPoint;
            }
            else
            {
                _pressedPoint = e.GetPosition(sender);
            }
        }

        void ITreeDataGridSelectionInteraction.OnPointerReleased(TreeDataGrid sender, PointerReleasedEventArgs e)
        {
            if (!e.Handled &&
                _pressedPoint != s_InvalidPoint &&
                e.Source is Control source &&
                sender.TryGetRow(source, out var row))
            {
                var p = e.GetPosition(sender);
                if (Math.Abs(p.X - _pressedPoint.X) <= 3 || Math.Abs(p.Y - _pressedPoint.Y) <= 3)
                    PointerSelect(sender, row, e);
            }
        }

        void ITreeDataGridSelectionInteraction.OnTextInput(TreeDataGrid sender, TextInputEventArgs e)
        {
            HandleTextInput(e.Text, sender, _source.Rows.ModelIndexToRowIndex(AnchorIndex));
        }

        protected internal override IEnumerable<TModel>? GetChildren(TModel node)
        {
            if (_source is HierarchicalTreeDataGridSource<TModel> treeSource)
            {
                return treeSource.GetModelChildren(node);
            }

            return null;
        }

        protected override void OnSourceCollectionChangeFinished()
        {
            if (_raiseViewSelectionChanged)
            {
                _viewSelectionChanged?.Invoke(this, EventArgs.Empty);
                _raiseViewSelectionChanged = false;
            }
        }

        private void PointerSelect(TreeDataGrid sender, TreeDataGridRow row, PointerEventArgs e)
        {
            var point = e.GetCurrentPoint(sender);

            var commandModifiers = sender.GetPlatformSettings()?.HotkeyConfiguration.CommandModifiers;
            var toggleModifier = commandModifiers is not null && e.KeyModifiers.HasFlag(commandModifiers);
            var isRightButton = point.Properties.PointerUpdateKind is PointerUpdateKind.RightButtonPressed or
                PointerUpdateKind.RightButtonReleased;

            UpdateSelection(
                sender,
                row.RowIndex,
                select: true,
                rangeModifier: e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                toggleModifier: toggleModifier,
                rightButton: isRightButton);
            e.Handled = true;
        }

        private void UpdateSelection(
            TreeDataGrid treeDataGrid,
            int rowIndex,
            bool select = true,
            bool rangeModifier = false,
            bool toggleModifier = false,
            bool rightButton = false)
        {
            var modelIndex = _source.Rows.RowIndexToModelIndex(rowIndex);

            if (modelIndex == default)
                return;

            var mode = SingleSelect ? SelectionMode.Single : SelectionMode.Multiple;
            var multi = (mode & SelectionMode.Multiple) != 0;
            var toggle = (toggleModifier || (mode & SelectionMode.Toggle) != 0);
            var range = multi && rangeModifier;

            if (!select)
            {
                if (IsSelected(modelIndex) && !treeDataGrid.QueryCancelSelection())
                    Deselect(modelIndex);
            }
            else if (rightButton)
            {
                if (IsSelected(modelIndex) == false && !treeDataGrid.QueryCancelSelection())
                    SelectedIndex = modelIndex;
            }
            else if (range)
            {
                if (!treeDataGrid.QueryCancelSelection())
                {
                    var anchorRowIndex = Math.Max(_source.Rows.ModelIndexToRowIndex(RangeAnchorIndex), 0);

                    using (BatchUpdate())
                    {
                        // With the toggle modifier as well (Ctrl+Shift) the range is added to the
                        // selection; otherwise it replaces it. Either way the range anchor stays.
                        if (!toggleModifier)
                            Clear();
                        SelectRows(anchorRowIndex, rowIndex);
                    }
                }
            }
            else if (multi && toggle)
            {
                if (!treeDataGrid.QueryCancelSelection())
                {
                    using (BatchUpdate())
                    {
                        if (IsSelected(modelIndex) == true)
                            Deselect(modelIndex);
                        else
                            Select(modelIndex);

                        // As in a Windows list view, a Ctrl+click moves both anchors to the
                        // clicked row, whether it selected or deselected it, so a following
                        // Shift+click or Shift+arrow range starts there.
                        AnchorIndex = modelIndex;
                        RangeAnchorIndex = modelIndex;
                    }
                }
            }
            else if (toggle)
            {
                if (!treeDataGrid.QueryCancelSelection())
                    SelectedIndex = (SelectedIndex == modelIndex) ? -1 : modelIndex;
            }
            else if (SelectedIndex != modelIndex || Count > 1)
            {
                if (!treeDataGrid.QueryCancelSelection())
                    SelectedIndex = modelIndex;
            }
        }

        private bool TryKeyExpandCollapse(
            TreeDataGrid treeDataGrid,
            NavigationDirection direction,
            TreeDataGridRow focused)
        {
            if (treeDataGrid.RowsPresenter is null || focused.RowIndex < 0)
                return false;

            var row = _source.Rows[focused.RowIndex];

            if (row is IExpander expander)
            {
                if (direction == NavigationDirection.Right && !expander.IsExpanded)
                {
                    expander.IsExpanded = true;
                    return true;
                }
                else if (direction == NavigationDirection.Left && expander.IsExpanded)
                {
                    expander.IsExpanded = false;
                    return true;
                }
            }

            return false;
        }

        private bool MoveSelection(
            TreeDataGrid treeDataGrid,
            NavigationDirection direction,
            bool rangeModifier,
            bool addRange,
            TreeDataGridRow? focused)
        {
            if (treeDataGrid.RowsPresenter is null || _source.Columns.Count == 0 || _source.Rows.Count == 0)
                return false;

            var currentRowIndex = focused?.RowIndex ?? _source.Rows.ModelIndexToRowIndex(SelectedIndex);
            int newRowIndex;

            if (direction == NavigationDirection.First || direction == NavigationDirection.Last)
            {
                newRowIndex = direction == NavigationDirection.First ? 0 : _source.Rows.Count - 1;
            }
            else
            {
                (var x, var y) = direction switch
                {
                    NavigationDirection.Up => (0, -1),
                    NavigationDirection.Down => (0, 1),
                    NavigationDirection.Left => (-1, 0),
                    NavigationDirection.Right => (1, 0),
                    _ => (0, 0)
                };

                newRowIndex = Math.Max(0, Math.Min(currentRowIndex + y, _source.Rows.Count - 1));
            }

            if (newRowIndex != currentRowIndex)
                UpdateSelection(treeDataGrid, newRowIndex, true, rangeModifier, toggleModifier: addRange);

            if (newRowIndex != currentRowIndex)
            {
                treeDataGrid.RowsPresenter?.BringIntoView(newRowIndex);
                FocusRow(treeDataGrid, treeDataGrid.TryGetRow(newRowIndex));
                return true;
            }
            else
            {
                return false;
            }
        }

        private static bool IsSelectAllGesture(TreeDataGrid sender, KeyEventArgs e)
        {
            // The platform's Select All gestures are built from its command modifier (Ctrl, or Cmd
            // on macOS).
            if (sender.GetPlatformSettings()?.HotkeyConfiguration is { } hotkeys)
            {
                foreach (var gesture in hotkeys.SelectAll)
                {
                    if (gesture.Matches(e))
                        return true;
                }
            }

            return false;
        }

        private static void FocusRow(TreeDataGrid owner, Control? control)
        {
            if (!owner.TryGetRow(control, out var row) || row.CellsPresenter is null)
                return;

            // Get the column index of the currently focused cell if possible: we'll try to focus the
            // same column in the new row.
            if (TopLevel.GetTopLevel(owner)?.FocusManager is { } focusManager &&
                focusManager.GetFocusedElement() is Control currentFocus &&
                owner.TryGetCell(currentFocus, out var currentCell) &&
                row.TryGetCell(currentCell.ColumnIndex) is { }  newCell &&
                newCell.Focusable)
            {
                newCell.Focus();
            }
            else
            {
                // Otherwise, just focus the first focusable cell in the row.
                foreach (var cell in row.CellsPresenter.GetRealizedElements())
                {
                    if (cell.Focusable)
                    {
                        cell.Focus();
                        break;
                    }
                }
            }
        }
    }
}
