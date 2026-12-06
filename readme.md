# Avalonia `TreeDataGrid`, maintained for Avalonia 12

This is a maintained(ish) fork of the MIT-licensed `TreeDataGrid` control for [Avalonia](https://github.com/AvaloniaUI/Avalonia).
The upstream repository was archived in 2025 and the control continued as a commercial component; this fork keeps the
open-source version alive, ported to Avalonia 12, with fixes and the features a file-manager style list needs.

- **Status:** actively maintained(ish). The default branch is `avalonia-12`; `master` is upstream's last state. I'll try to keep this up-to-date, but it is not a huge focus for me. If someone else wants to take it, please do.
- **Targets:** Avalonia 12.2.1 or later, `net8.0` and `net10.0`.
- **License:** MIT, as upstream (see [licence.md](licence.md)).

## Using it

There is no NuGet package of this fork yet (the `Avalonia.Controls.TreeDataGrid` package id on nuget.org belongs to
AvaloniaUI, and its newer versions are the commercial ones). Reference the project instead, for example as a git
submodule:

```xml
<ProjectReference Include="external/Avalonia.Controls.TreeDataGrid/src/Avalonia.Controls.TreeDataGrid/Avalonia.Controls.TreeDataGrid.csproj" />
```

The namespace stays `Avalonia.Controls`, so it is a drop-in replacement for upstream 11.x apart from the changes below.
The [docs](#getting-started) still apply; where installation says to add the NuGet package, use the project reference.

## Changes from upstream

### Avalonia 12 port
- Builds against Avalonia 12 (focus, platform-settings and drag-and-drop API changes).
- Row drag-and-drop uses Avalonia 12's `DataTransfer` API. `DragInfo.DataFormat` is now a `DataFormat<DragInfo>`
  (an in-process format) instead of a string constant.
- Tests run on xunit v3 with Avalonia's headless platform, on both target frameworks.

### New features
- **Select all:** `SelectAll()` on the row selection model (and `ITreeDataGridRowSelectionModel`), and Ctrl+A
  (Cmd+A on macOS) when multiple selection is allowed.
- **Ctrl+Home / Ctrl+End** move to the first / last row; with Shift they extend the selection.
- **Reorder columns by dragging a header:** `CanUserReorderColumns` (default `true`), a `ColumnReordered` event to
  persist the order, and `ColumnList<TModel>.Move`. Escape cancels a drag in progress. Works when the source's columns
  are a `ColumnList`.
- **Hide and show columns at runtime:** `IsVisible` on columns (`ColumnBase<TModel>`; a default member on `IColumn`).
  A hidden column takes no space, is skipped by keyboard navigation and comes back at its previous width.

### Behavior changes (they follow Windows file-list conventions)
- Multiple selection is the default (`SingleSelect` defaults to `false`).
- Ctrl+click moves the range anchor to the clicked row, so a following Shift range starts there.
- Ctrl+Shift+click and Ctrl+Shift with Home/End, arrows or PageUp/PageDown add the range to the selection instead
  of replacing it.
- Shift+PageUp / Shift+PageDown extend the selection.

### Fixes and performance
- Shift ranges are selected as ranges instead of row by row (Shift+Ctrl+End on 100,000 rows: from about 87 ms to
  about 2 ms), including sorted and hierarchical sources.
- The cell selection model's range selection used a row index where a model index was needed (wrong rows on sorted
  sources).
- The sorted column is remembered by column rather than by header control, so sorting survives column reordering.

### Known limitations
- If a column is hidden while one of its cells has keyboard focus, that cell stays drawn until focus moves.

---

# Original README (upstream, archived)

The text below is upstream's README as of its last commit, kept for reference. The notice at its top describes the
upstream repository, not this fork.

> [!IMPORTANT]  
> # Important Notice: Repository Archived
> 
> This repository has been archived and is no longer actively maintained.
> 
> The `TreeDataGrid` control is moving to Avalonia Accelerate as a commercially supported component, where it will continue to receive updates, improvements, and professional support.
> 
> We previously opened a call for community maintainers to continue maintaining this as an open-source project, but unfortunately no maintainers came forward to take on this responsibility.
>
> ## What This Means
>
> - No further updates: This repository will not receive bug fixes, feature updates, or dependency updates
> - Issues and PRs closed: We will not be accepting new issues or pull requests
> - Code remains available: The existing code will remain accessible for reference and forking under its current license
>
> ## For Current Users
>If you rely on TreeDataGrid in your projects, you have several options:
> 
> - Continue using the current version - The existing code will remain available
> - Upgrade to Avalonia Accelerate - Get continued support and updates through our commercial offering
> - Fork the repository - Maintain your own version if that better suits your needs
>
> We appreciate everyone who has contributed to and used this control over the years. Thank you for being part of the Avalonia community.

[![NuGet](https://img.shields.io/nuget/v/Avalonia.Controls.TreeDataGrid.svg)](https://www.nuget.org/packages/Avalonia.Controls.TreeDataGrid/)
# Avalonia `TreeDataGrid`

## Introduction

`TreeDataGrid` is a control for the [Avalonia](https://github.com/AvaloniaUI/Avalonia) UI framework which displays hierarchical and tabular data together in a single view. It is a combination of a `TreeView` and `DataGrid` control.

The control has two modes of operation:

- Hierarchical: data is displayed in a tree with optional columns
- Flat: data is displayed in a 2D table, similar to other `DataGrid` controls

An example of `TreeDataGrid` displaying hierarchical data:

![TreeDataGrid in hierarchical mode](docs/images/files.png)

An example of `TreeDataGrid` displaying flat data:

![TreeDataGrid in hierarchical mode](docs/images/countries.png)

## Current Status

We accept issues and pull requests but we answer and review only pull requests and issues that are created by our customers. It's a quite big project and servicing all issues and pull requests will require more time than we have. But feel free to open issues and pull requests because they may be useful for us!

## Getting Started

- [Installation](docs/installation.md)
- [Creating a flat `TreeDataGrid`](docs/get-started-flat.md)
- [Creating a hierarchical `TreeDataGrid`](docs/get-started-hierarchical.md)
- [Supported column types](docs/column-types.md)
- [Selection](docs/selection.md)
