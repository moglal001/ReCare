using Microsoft.EntityFrameworkCore;

namespace UsedMedicalDevicesMarketplace.DTOs;

/// <summary>Standard envelope for every API response.
/// Success: { success: true, data, message }. Failure: { success: false, message, errors }.</summary>
public class ApiResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public string? Message { get; set; }
    public List<string>? Errors { get; set; }

    public static ApiResponse<T> Ok(T? data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public static ApiResponse<T> Fail(string message, List<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors };
}

/// <summary>One page of a list endpoint. Every list endpoint accepts
/// ?page=1&amp;pageSize=20 and returns ApiResponse&lt;PagedResult&lt;T&gt;&gt;.</summary>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

/// <summary>Shared pagination helpers for list endpoints.</summary>
public static class Pagination
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;
        return (page, pageSize);
    }

    public static async Task<PagedResult<TDto>> ToPagedResultAsync<TEntity, TDto>(
        IQueryable<TEntity> query, int page, int pageSize, Func<TEntity, TDto> map)
    {
        (page, pageSize) = Normalize(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<TDto>
        {
            Items = items.Select(map).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }
}
