using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls.Utils;

namespace Avalonia.Controls.Models.TreeDataGrid
{
    /// <summary>
    /// An implementation of <see cref="IColumns"/> that stores its columns in a list.
    /// </summary>
    public class ColumnList<TModel> : NotifyingListBase<IColumn<TModel>>, IColumns, IReorderableColumns
    {
        private readonly List<IColumn<TModel>> _observedColumns = new();
        private bool _initialized;
        private double _viewportWidth;

        public ColumnList()
        {
            CollectionChanged += OnCollectionChanged;
        }

        public event EventHandler? LayoutInvalidated;

        public void AddRange(IEnumerable<IColumn<TModel>> items)
        {
            foreach (var item in items)
                Add(item);
        }

        public Size CellMeasured(int columnIndex, int rowIndex, Size size)
        {
            var column = (IUpdateColumnLayout)this[columnIndex];
            _initialized = true;

            if (!column.IsVisible)
                return new Size(0, size.Height);

            return new Size(column.CellMeasured(size.Width, rowIndex), size.Height);
        }

        public (int index, double x) GetColumnAt(double x)
        {
            var start = 0.0;

            for (var i = 0; i < Count; ++i)
            {
                var column = this[i];

                // Hidden columns take no width.
                if (!column.IsVisible)
                    continue;

                var end = start + column.ActualWidth;
                if (x >= start && x < end)
                    return (i, start);
                if (double.IsNaN(column.ActualWidth))
                    return (-1, -1);
                start += column.ActualWidth;
            }

            return (-1, -1);
        }

        public double GetEstimatedWidth(double constraint)
        {
            var hasStar = false;
            var totalMeasured = 0.0;
            var measuredCount = 0;
            var unmeasuredCount = 0;

            for (var i = 0; i < Count; ++i)
            {
                var column = (IUpdateColumnLayout)this[i];

                if (!column.IsVisible)
                    continue;

                if (column.Width.IsStar)
                {
                    hasStar = true;
                    totalMeasured += column.MinActualWidth;
                }
                else if (!double.IsNaN(column.ActualWidth))
                {
                    totalMeasured += column.ActualWidth;
                    ++measuredCount;
                }
                else
                    ++unmeasuredCount;
            }

            // If there are star columns, and all measured columns fit within the available space
            // then we will fill the available space.
            if (hasStar && !double.IsInfinity(constraint) && totalMeasured < constraint)
                return constraint;

            // If there are a mix of measured and unmeasured columns then use the measured columns
            // to estimate the size of the unmeasured columns.
            if (measuredCount > 0 && unmeasuredCount > 0)
            {
                var estimated = (totalMeasured / measuredCount) * unmeasuredCount;
                return totalMeasured + estimated;
            }

            return totalMeasured;
        }

        public void CommitActualWidths() => UpdateColumnSizes();

        /// <summary>
        /// Moves a column to a new index in the list.
        /// </summary>
        /// <param name="oldIndex">The index of the column to move.</param>
        /// <param name="newIndex">The index the column has after the move.</param>
        public void Move(int oldIndex, int newIndex)
        {
            if (oldIndex < 0 || oldIndex >= Count)
                throw new ArgumentOutOfRangeException(nameof(oldIndex));
            if (newIndex < 0 || newIndex >= Count)
                throw new ArgumentOutOfRangeException(nameof(newIndex));
            if (oldIndex != newIndex)
                MoveItem(oldIndex, newIndex);
        }

        // An expander column cannot be moved: a hierarchical source refuses it.
        bool IReorderableColumns.CanMove(int index) =>
            index >= 0 && index < Count && this[index] is not IExpanderColumn<TModel>;

        public void SetColumnWidth(int columnIndex, GridLength width)
        {
            var column = this[columnIndex];

            if (width != column.Width)
            {
                ((IUpdateColumnLayout)column).SetWidth(width);
                LayoutInvalidated?.Invoke(this, EventArgs.Empty);
                UpdateColumnSizes();
            }
        }

        public void ViewportChanged(Rect viewport)
        {
            if (_viewportWidth != viewport.Width)
            {
                _viewportWidth = viewport.Width;
                if (_initialized)
                    UpdateColumnSizes();
            }
        }

        IColumn IReadOnlyList<IColumn>.this[int index] => this[index];
        IEnumerator<IColumn> IEnumerable<IColumn>.GetEnumerator() => GetEnumerator();

        private void UpdateColumnSizes()
        {
            var totalStars = 0.0;
            var availableSpace = _viewportWidth;
            var invalidated = false;

            // First commit the actual width for all non-star width columns and get a total of the
            // number of stars for star width columns. Hidden columns take no space and keep their
            // actual width for when they are shown again.
            for (var i = 0; i < Count; ++i)
            {
                var column = (IUpdateColumnLayout)this[i];

                if (!column.IsVisible)
                    continue;

                if (!column.Width.IsStar)
                {
                    invalidated |= column.CommitActualWidth();
                    availableSpace -= NotNaN(column.ActualWidth);
                }
                else
                    totalStars += column.Width.Value;
            }

            if (totalStars > 0)
            {
                // Size the star columns.
                var starWidthWasConstrained = false;
                var used = 0.0;

                availableSpace = Math.Max(0, availableSpace);

                // Do a first pass to calculate star column widths.
                for (var i = 0; i < Count; ++i)
                {
                    var column = (IUpdateColumnLayout)this[i];

                    if (column.IsVisible && column.Width.IsStar)
                    {
                        column.CalculateStarWidth(availableSpace, totalStars);
                        used += NotNaN(column.ActualWidth);
                        starWidthWasConstrained |= column.StarWidthWasConstrained;
                    }
                }

                // If the width of any star columns was constrained by their min/max size, and we
                // actually had any space to distribute between star columns, then we need to update
                // the star width for the non-constrained columns.
                if (starWidthWasConstrained && MathUtilities.GreaterThan(availableSpace, 0))
                {
                    for (var i = 0; i < Count; ++i)
                    {
                        var column = (IUpdateColumnLayout)this[i];

                        if (column.IsVisible && column.StarWidthWasConstrained)
                        {
                            availableSpace -= column.ActualWidth;
                            totalStars -= column.Width.Value;
                        }
                    }

                    for (var i = 0; i < Count; ++i)
                    {
                        var column = (IUpdateColumnLayout)this[i];
                        if (column.IsVisible && column.Width.IsStar && !column.StarWidthWasConstrained)
                            column.CalculateStarWidth(availableSpace, totalStars);
                    }
                }

                // Finally commit the star column widths.
                for (var i = 0; i < Count; ++i)
                {
                    var column = (IUpdateColumnLayout)this[i];

                    if (column.IsVisible && column.Width.IsStar)
                    {
                        invalidated |= column.CommitActualWidth();
                    }
                }
            }

            if (invalidated)
                LayoutInvalidated?.Invoke(this, EventArgs.Empty);
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            // Watch every column in the list for IsVisible changes. Column lists are short, so
            // re-subscribing on every change is simpler than tracking each kind of change.
            foreach (var column in _observedColumns)
                column.PropertyChanged -= OnColumnPropertyChanged;

            _observedColumns.Clear();

            foreach (var column in this)
            {
                column.PropertyChanged += OnColumnPropertyChanged;
                _observedColumns.Add(column);
            }
        }

        private void OnColumnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IColumn.IsVisible))
            {
                if (_initialized)
                    UpdateColumnSizes();
                LayoutInvalidated?.Invoke(this, EventArgs.Empty);
            }
        }

        private static double NotNaN(double v) => double.IsNaN(v) ? 0 : v;
    }
}
