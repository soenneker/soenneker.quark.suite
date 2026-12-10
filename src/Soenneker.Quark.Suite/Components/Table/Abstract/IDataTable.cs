using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Soenneker.DataTables.Dtos.ServerSideRequest;

namespace Soenneker.Quark;

/// <summary>
/// Interface for the DataTable component
/// </summary>
public interface IDataTable : ICancellableElement
{
    /// <summary>Optional typed records and columns. Omit to compose table markup as before.</summary>
    DataTableData? Data { get; set; }
    /// <summary>Filters, search, sorting and column preferences for typed data.</summary>
    QuarkViewState State { get; set; }
    /// <summary>Receives updated typed view state; supports SavedViews.</summary>
    EventCallback<QuarkViewState> StateChanged { get; set; }
    /// <summary>Debounce delay for typed server search, in milliseconds.</summary>
    int SearchDebounceMilliseconds { get; set; }
    /// <summary>Uses a continuously scrolling measured row window instead of the default paged presentation.</summary>
    bool Virtualize { get; set; }
    /// <summary>Stable keys for all currently loaded rows, in display order.</summary>
    IReadOnlyList<string> RowKeys { get; set; }
    /// <summary>Renders td/th cells for a full collection index inside the generated tr. Selection state belongs to the data model.</summary>
    RenderFragment<int>? RowTemplate { get; set; }
    /// <summary>Table header markup used in virtual mode, typically a Thead.</summary>
    RenderFragment? HeaderContent { get; set; }
    /// <summary>Column count used by spacer rows.</summary>
    int VirtualColumnCount { get; set; }
    /// <summary>Height of the virtual scrolling surface.</summary>
    CssValue<HeightBuilder>? ViewportHeight { get; set; }
    /// <summary>Whether another page can be appended.</summary>
    bool HasMoreRows { get; set; }
    /// <summary>Loads and appends the next page. Sorting and filtering should replace RowKeys and reset their data.</summary>
    EventCallback LoadMoreRows { get; set; }

    /// <summary>Bind to control a single expanded detail row by its stable key. Null collapses all details. Without a binding, detail rows expand independently.</summary>
    string? ExpandedRowKey { get; set; }
    /// <summary>Receives the requested detail row key or null when the open row is collapsed.</summary>
    EventCallback<string?> ExpandedRowKeyChanged { get; set; }
    /// <summary>Allows clicking a typed row to toggle its detail template. Interactive content in custom cell templates can stop click propagation.</summary>
    bool ExpandOnRowClick { get; set; }

    /// <summary>Enables checkbox cells on rows with SelectionKey or SelectionHeader set. Defaults to false.</summary>
    bool SelectionEnabled { get; set; }

    /// <summary>The stable, unique keys of selectable rows on the current page. Select all only affects these keys.
    /// Update this collection when paging or filtering. Keys outside it remain selected until explicitly cleared.</summary>
    IReadOnlyCollection<string> SelectableRowKeys { get; set; }

    /// <summary>Selected stable row keys, including selections on other pages. Supports two-way binding.
    /// Replace this collection to update selection externally. Disabling selection preserves these keys.</summary>
    IReadOnlyCollection<string> SelectedKeys { get; set; }

    /// <summary>Invoked with a new collection when selection changes; supplied collections are never mutated.</summary>
    EventCallback<IReadOnlyCollection<string>> SelectedKeysChanged { get; set; }

    /// <summary>Optional bulk actions shown beside the selected count above the table. Column headings remain visible.</summary>
    RenderFragment? SelectionContent { get; set; }

    /// <summary>Whether all selectable keys on this page are selected. False for an empty page.</summary>
    bool AllRowsSelected { get; }

    /// <summary>Whether only some selectable keys on this page are selected.</summary>
    bool SomeRowsSelected { get; }

    /// <summary>Returns whether a stable row key is selected.</summary>
    bool IsRowSelected(string key);

    /// <summary>Changes one selectable row. Ignored while loading or selection is disabled.</summary>
    Task SetRowSelected(string key, bool selected);

    /// <summary>Selects or deselects the current page's selectable keys, preserving selections on other pages.
    /// Ignored while loading or selection is disabled. Does not select unloaded server-side results.</summary>
    Task SelectAllRows(bool selected);

    /// <summary>Clears all selected keys, including selections on other pages.</summary>
    Task ClearSelection();

    /// <summary>
    /// Gets the current page number
    /// </summary>
    int CurrentPage { get; }

    /// <summary>
    /// Gets the current page size
    /// </summary>
    int PageSize { get; }

    /// <summary>
    /// Gets the total number of pages
    /// </summary>
    int TotalPages { get; }

    /// <summary>
    /// Gets the total number of records
    /// </summary>
    int TotalRecordsCount { get; }

    /// <summary>Whether the record count is exact rather than an estimate used to navigate continuation pages.</summary>
    bool HasExactTotalRecords { get; }

    /// <summary>
    /// Gets whether the data table has loaded data at least once
    /// </summary>
    bool HasLoadedOnce { get; }

    /// <summary>
    /// Gets whether an internal request or externally supplied loading state is active.
    /// Sets the external loading state without overriding an active internal request.
    /// Loading retains table content and shows an overlay; OverlayContent can replace the default overlay.
    /// </summary>
    bool IsLoading { get; set; }

    /// <summary>
    /// Positions the default loading spinner at the top center of the table area, 3.5rem from the top to leave a small gap below the default header.
    /// Defaults to false, which vertically centers the spinner. Does not affect custom OverlayContent.
    /// </summary>
    bool LoadingAtTop { get; set; }

    /// <summary>Whether table rows blur while loading, including searches, sorting, and paging. Defaults to false.
    /// Disabling blur preserves the loading indicator and prevents row interaction while loading.</summary>
    bool BlurWhileLoading { get; set; }

    /// <summary>
    /// Gets or sets whether column widths use fixed table layout, preventing cell content changes from resizing columns.
    /// Widths come from column definitions or the first row; unspecified columns share the remaining space.
    /// Requires a table width other than auto (the default is full width).
    /// </summary>
    bool FixedLayout { get; set; }

    /// <summary>
    /// Measures column content and reserves extra space so small updates do not shift the table.
    /// Widths grow only when the reserved space is exceeded, and reset on container resize or column changes.
    /// Takes precedence over FixedLayout. Defaults to false. Authored colgroups and rowspans retain native layout.
    /// </summary>
    bool AdaptiveLayout { get; set; }

    /// <summary>Gets or sets the measurement limits and extra space used by adaptive layout.</summary>
    TableColumnSizingOptions ColumnSizing { get; set; }

    /// <summary>
    /// Gets the current search term
    /// </summary>
    string? SearchTerm { get; }

    /// <summary>
    /// Gets the current sort by field
    /// </summary>
    string? SortBy { get; }

    /// <summary>
    /// Gets the current sort direction
    /// </summary>
    string? SortDirection { get; }

    /// <summary>
    /// Gets the data table options
    /// </summary>
    DataTableOptions Options { get; }

    /// <summary>
    /// Handles the column sort callback.
    /// </summary>
    /// <param name="columnIndex">Column Index for the handle column sort operation.</param>
    /// <returns>A task that completes when the handle column sort operation is complete.</returns>
    ValueTask HandleColumnSort(int columnIndex);

    /// <summary>
    /// Registers a column header component and returns its index
    /// </summary>
    /// <param name="columnHeader">The column header component to register</param>
    /// <returns>The column index</returns>
    int RegisterColumn(Th columnHeader);

    /// <summary>
    /// Handles search from child components
    /// </summary>
    /// <param name="searchTerm">Search Term for the handle search operation.</param>
    /// <returns>A task that completes when the handle search operation is complete.</returns>
    ValueTask HandleSearch(string searchTerm);

    /// <summary>
    /// Handles navigation to a specific page
    /// </summary>
    /// <param name="page">Browser page to inspect or control.</param>
    /// <returns>A task that completes when the handle go to page operation is complete.</returns>
    ValueTask HandleGoToPage(int page);

    /// <summary>
    /// Handles changing the number of records requested per page.
    /// </summary>
    /// <param name="pageSize">Maximum number of items to request per page.</param>
    /// <returns>A task that completes when the handle page size changed operation is complete.</returns>
    ValueTask HandlePageSizeChanged(int pageSize);

    /// <summary>
    /// Navigates to a specific page
    /// </summary>
    /// <param name="page">Browser page to inspect or control.</param>
    /// <returns>A task that completes when the go to page operation is complete.</returns>
    ValueTask GoToPage(int page);

    /// <summary>
    /// Clears all current sorting and resets to first page
    /// </summary>
    /// <returns>A task that completes when the Data Table has been cleared.</returns>
    ValueTask ClearSorting();

    /// <summary>
    /// Resets the table to its initial state (clears sorting and goes to first page)
    /// </summary>
    /// <returns>A task that completes when the reset operation is complete.</returns>
    ValueTask Reset();

    /// <summary>
    /// Gets the current list of orders
    /// </summary>
    /// <returns>A copy of the current orders</returns>
    List<DataTableOrderRequest> GetCurrentOrders();

    /// <summary>
    /// Sets the orders programmatically and triggers a reload
    /// </summary>
    /// <param name="orders">orders to process.</param>
    /// <returns>A task that completes when the orders has been stored.</returns>
    ValueTask SetOrders(List<DataTableOrderRequest> orders);

    /// <summary>
    /// Gets the current sort direction for a column index
    /// </summary>
    /// <param name="columnIndex">The column index</param>
    /// <returns>The sort direction ("asc", "desc", or null if not sorted)</returns>
    string? GetSortDirection(int columnIndex);

    /// <summary>
    /// Gets the CSS class for a column index based on its sort state
    /// </summary>
    /// <param name="columnIndex">The column index</param>
    /// <returns>The CSS class for the sort state</returns>
    string GetSortClassByIndex(int columnIndex);

    /// <summary>
    /// Gets the sort indicator for a column index
    /// </summary>
    /// <param name="columnIndex">The column index</param>
    /// <returns>The sort indicator (↑, ↓, or ↕)</returns>
    string GetSortIndicatorByIndex(int columnIndex);

    /// <summary>
    /// Cancels any ongoing operations and resets the loading state
    /// </summary>
    /// <returns>A task that completes when the cancel operations operation is complete.</returns>
    ValueTask CancelOperations();

    /// <summary>
    /// Updates the continuation token paging with response data
    /// </summary>
    /// <param name="recordCount">The number of records in the current response</param>
    /// <param name="continuationToken">The continuation token from the response</param>
    /// <param name="tokenUsedForCurrentPage">The continuation token that was used to reach the current page</param>
    void UpdateContinuationTokenPaging(int recordCount, string? continuationToken, string? tokenUsedForCurrentPage = null);
} 
