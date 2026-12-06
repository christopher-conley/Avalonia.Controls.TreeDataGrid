using System;
using System.Collections.Generic;

namespace Avalonia.Controls.Selection
{
    public interface ITreeDataGridRowSelectionModel : ITreeSelectionModel, ITreeDataGridSelection
    {
        /// <summary>
        /// Selects every row. Has no effect when <see cref="ITreeSelectionModel.SingleSelect"/> is true.
        /// </summary>
        void SelectAll();
    }

    public interface ITreeDataGridRowSelectionModel<T> : ITreeDataGridRowSelectionModel
    {
        new T? SelectedItem { get; }
        new IReadOnlyList<T?> SelectedItems { get; }
        new event EventHandler<TreeSelectionModelSelectionChangedEventArgs<T>>? SelectionChanged;
    }
}
