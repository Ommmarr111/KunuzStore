namespace Kunuz.Application.Common.Models;

public sealed record PagedResult<T>(IReadOnlyList<T> Data, int Total, int Page, int PageSize);
