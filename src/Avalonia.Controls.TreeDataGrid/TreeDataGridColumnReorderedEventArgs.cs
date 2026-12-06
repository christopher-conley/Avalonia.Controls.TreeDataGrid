using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Interactivity;

namespace Avalonia.Controls
{
    /// <summary>
    /// Provides data for the <see cref="TreeDataGrid.ColumnReordered"/> event.
    /// </summary>
    public class TreeDataGridColumnReorderedEventArgs : RoutedEventArgs
    {
        public TreeDataGridColumnReorderedEventArgs(IColumn column, int oldIndex, int newIndex)
            : base(TreeDataGrid.ColumnReorderedEvent)
        {
            Column = column;
            OldIndex = oldIndex;
            NewIndex = newIndex;
        }

        /// <summary>
        /// Gets the column that was moved.
        /// </summary>
        public IColumn Column { get; }

        /// <summary>
        /// Gets the index the column had in the source's column list before it was moved.
        /// </summary>
        public int OldIndex { get; }

        /// <summary>
        /// Gets the index the column has in the source's column list after it was moved.
        /// </summary>
        public int NewIndex { get; }
    }
}
