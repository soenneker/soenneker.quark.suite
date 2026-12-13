using Microsoft.Extensions.Logging;
using Soenneker.DataTables.Dtos.ServerResponse;
using Soenneker.DataTables.Dtos.ServerSideRequest;
using Soenneker.Dtos.Results.Paged;
using Soenneker.Quark.Suite.Demo.Dtos;
using Soenneker.Utils.AutoBogus;
using Soenneker.Utils.Delay;
using Soenneker.Extensions.String;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System;

namespace Soenneker.Quark.Suite.Demo.Services;

public class EmployeeService
{
    private readonly ILogger<EmployeeService> _logger;
    private readonly List<Employee> _employees;

    public EmployeeService(ILogger<EmployeeService> logger)
    {
        _logger = logger;
        
        var faker = new AutoFaker<Employee>()
            .RuleFor(e => e.Id, f => f.Random.Int(1, 1000))
            .RuleFor(e => e.Name, f => f.Person.FullName)
            .RuleFor(e => e.Email, (f, e) => f.Internet.Email(e.Name))
            .RuleFor(e => e.Department, f => f.PickRandom("Engineering", "Marketing", "Sales", "HR", "Finance", "Operations"))
            .RuleFor(e => e.Salary, f => f.Random.Decimal(30000, 150000))
            .RuleFor(e => e.HireDate, f => f.Date.Past(5))
            .RuleFor(e => e.Status, f => f.PickRandom("Active", "Inactive", "On Leave"));

        _employees = faker.Generate(150);
        _logger.LogInformation("EmployeeService initialized with {Count} employee records", _employees.Count);
    }

    public async Task<DataTableServerResponse> GetEmployees(DataTableServerSideRequest serverSideRequest, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Server-side request: Start={Start}, Length={Length}, Search='{Search}', ContinuationToken='{Token}'", 
            serverSideRequest.Start, serverSideRequest.Length, serverSideRequest.Search?.Value, serverSideRequest.ContinuationToken ?? "null");

        var filteredData = FilterForPaging(serverSideRequest.Search?.Value, includeId: true);
        int totalRecords = filteredData.Count;
        var pagedData = ApplySorting(filteredData, serverSideRequest).Skip(serverSideRequest.Start).Take(serverSideRequest.Length);
        var tableData = new List<List<string>>(1 + Math.Clamp(serverSideRequest.Length, 0, totalRecords));

        // Add headers as the first row
        tableData.Add([
            "Name",
            "Department", 
            "Email",
            "Salary",
            "Hire Date",
            "Status",
            "Id"
        ]);

        foreach (var employee in pagedData)
        {
            tableData.Add([
                employee.Name,
                employee.Department,
                employee.Email,
                employee.Salary.ToString("C"),
                employee.HireDate.ToString("MMM dd, yyyy"),
                employee.Status,
                employee.Id.ToString()
            ]);
        }

        await DelayUtil.Delay(500, _logger, cancellationToken);

        return DataTableServerResponse.Success(serverSideRequest.Draw, totalRecords, totalRecords, tableData);
    }

    public async Task<List<Employee>> GetFilteredEmployees(DataTableServerSideRequest serverSideRequest, CancellationToken cancellationToken = default)
    {
        var filteredData = ApplySearch(_employees, serverSideRequest.Search?.Value);

        return ApplySorting(filteredData, serverSideRequest).Skip(serverSideRequest.Start).Take(serverSideRequest.Length).ToList();
    }

    public int GetTotalCount()
    {
        return _employees.Count;
    }

    public int GetFilteredCount(DataTableServerSideRequest serverSideRequest)
    {
        return ApplySearch(_employees, serverSideRequest.Search?.Value).Count();
    }

    public List<Employee> GetAllEmployees()
    {
        return _employees.ToList();
    }

    public async Task<PagedResult<Employee>> GetEmployeesPaged(DataTableServerSideRequest serverSideRequest, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("GetEmployeesPaged: Start={Start}, Length={Length}, Search='{Search}', ContinuationToken='{Token}'", 
            serverSideRequest.Start, serverSideRequest.Length, serverSideRequest.Search?.Value, serverSideRequest.ContinuationToken ?? "null");

        var filteredData = FilterForPaging(serverSideRequest.Search?.Value, includeId: false);
        int totalRecords = filteredData.Count;
        var pagedData = ApplySorting(filteredData, serverSideRequest).Skip(serverSideRequest.Start).Take(serverSideRequest.Length).ToList();

        // Simulate continuation token logic
        string? continuationToken = null;
        if (serverSideRequest.Start + serverSideRequest.Length < totalRecords)
        {
            // Generate a simple continuation token for demo purposes
            continuationToken = $"page_{serverSideRequest.Start + serverSideRequest.Length}_{serverSideRequest.Length}";
        }

        await DelayUtil.Delay(500, _logger, cancellationToken);

        return new PagedResult<Employee>
        {
            Items = pagedData,
            TotalCount = totalRecords,
            PageSize = serverSideRequest.Length,
            ContinuationToken = continuationToken
        };
    }

    private IEnumerable<Employee> ApplySorting(IEnumerable<Employee> source, DataTableServerSideRequest request)
    {
        if (request.Order is not { Count: > 0 } orders) return source;
        _logger.LogDebug("Applying sorting: {OrderCount} orders", orders.Count);
        IOrderedEnumerable<Employee>? ordered = null;
        foreach (var order in orders)
        {
            _logger.LogDebug("Sorting column {Column} in direction {Direction}", order.Column, order.Dir);
            bool ascending = string.Equals(order.Dir, "asc", StringComparison.OrdinalIgnoreCase);
            ordered = order.Column switch
            {
                1 => SortBy(source, ordered, ascending, static e => e.Department),
                2 => SortBy(source, ordered, ascending, static e => e.Email),
                3 => SortBy(source, ordered, ascending, static e => e.Salary),
                4 => SortBy(source, ordered, ascending, static e => e.HireDate),
                5 => SortBy(source, ordered, ascending, static e => e.Status),
                6 => SortBy(source, ordered, ascending, static e => e.Id),
                _ => SortBy(source, ordered, ascending, static e => e.Name)
            };
        }
        return ordered ?? source;
    }

    private static IOrderedEnumerable<Employee> SortBy<TKey>(IEnumerable<Employee> source,
        IOrderedEnumerable<Employee>? ordered, bool ascending, Func<Employee, TKey> selector)
    {
        if (ordered is null) return ascending ? source.OrderBy(selector) : source.OrderByDescending(selector);
        return ascending ? ordered.ThenBy(selector) : ordered.ThenByDescending(selector);
    }

    private List<Employee> FilterForPaging(string? searchTerm, bool includeId)
    {
        // Both the record count and the requested page consume these matches.
        if (!searchTerm.HasContent()) return _employees;
        return _employees.FindAll(e => Matches(e, searchTerm) ||
            (includeId && e.Id.ToString().Contains(searchTerm, StringComparison.OrdinalIgnoreCase)));
    }

    private static IEnumerable<Employee> ApplySearch(IEnumerable<Employee> employees, string? searchTerm) =>
        searchTerm.HasContent() ? employees.Where(e => Matches(e, searchTerm)) : employees;

    private static bool Matches(Employee e, string searchTerm) =>
        e.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
        e.Department.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
        e.Email.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
        e.Status.Contains(searchTerm, StringComparison.OrdinalIgnoreCase);
}
