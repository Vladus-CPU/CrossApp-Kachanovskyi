namespace Web.Contracts;

public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null, int? StatusCode = null);

public sealed record ApiResult<T>(bool Ok, T? Data = default, string? Message = null, int? StatusCode = null);

public sealed record ProblemResponse(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
