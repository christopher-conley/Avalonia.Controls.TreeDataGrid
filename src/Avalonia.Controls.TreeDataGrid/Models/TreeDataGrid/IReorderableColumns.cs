namespace Avalonia.Controls.Models.TreeDataGrid
{
    /// <summary>
    /// Implemented by an <see cref="IColumns"/> collection whose columns the user can reorder by
    /// dragging their headers.
    /// </summary>
    internal interface IReorderableColumns
    {
        /// <summary>
        /// Gets a value indicating whether the column at the specified index can be moved.
        /// </summary>
        bool CanMove(int index);

        /// <summary>
        /// Moves the column at <paramref name="oldIndex"/> so that it ends up at <paramref name="newIndex"/>.
        /// </summary>
        void Move(int oldIndex, int newIndex);
    }
}
