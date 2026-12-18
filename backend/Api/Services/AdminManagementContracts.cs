namespace Api.Services;

public sealed record AdminPageDto<T>(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<T> Items);

public sealed class AdminApiException(int statusCode, string title, string detail) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

internal static class AdminPagination
{
    public static int GetOffset(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new AdminApiException(400, "Invalid pagination", "Page must be at least 1 and pageSize must be between 1 and 100.");

        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new AdminApiException(400, "Invalid pagination", "The requested page is outside the supported range.");

        return (int)offset;
    }

    public static DateTimeOffset ToUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
