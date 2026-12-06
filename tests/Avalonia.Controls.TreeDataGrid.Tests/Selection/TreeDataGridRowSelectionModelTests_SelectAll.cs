using System.Linq;
using Avalonia.Collections;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Headless.XUnit;
using Xunit;

namespace Avalonia.Controls.TreeDataGridTests
{
    public class TreeDataGridRowSelectionModelTests_SelectAll
    {
        [AvaloniaFact(Timeout = 10000)]
        public void SelectAll_In_A_Hierarchical_Source_Selects_The_Shown_Rows()
        {
            var roots = new AvaloniaList<Node>(Enumerable.Range(0, 3).Select(i => new Node
            {
                Id = i,
                Children = new AvaloniaList<Node>(Enumerable.Range(0, 2).Select(j => new Node { Id = (i * 10) + j })),
            }));
            var source = new HierarchicalTreeDataGridSource<Node>(roots)
            {
                Columns =
                {
                    new HierarchicalExpanderColumn<Node>(
                        new TextColumn<Node, int>("ID", x => x.Id),
                        x => x.Children),
                },
            };

            // Rows: 0, 1, 1-0, 1-1, 2 (only root 1 is expanded).
            source.Expand(new IndexPath(1));
            source.RowSelection!.SelectAll();

            Assert.Equal(
                new[] { "0", "1", "1.0", "1.1", "2" },
                source.RowSelection.SelectedIndexes.Select(x => string.Join(".", x)).OrderBy(x => x));
            Assert.Equal(5, source.RowSelection.Count);
            Assert.False(source.RowSelection.IsSelected(new IndexPath(0, 0)));
        }

        private class Node
        {
            public int Id { get; set; }
            public AvaloniaList<Node>? Children { get; set; }
        }
    }
}
