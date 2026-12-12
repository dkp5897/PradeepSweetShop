namespace PradeepSweetShop.Application.Common;

public enum Outcome { Success, Created, Empty, Invalid, Missing, Conflict, Unauthenticated, Forbidden, RateLimited, Unavailable }

// Application outcomes have no HTTP or framework dependencies. The API maps
// these outcomes to status codes, headers and resource locations.
public sealed record AppResult(Outcome Outcome, object? Value = null, object? ResourceId = null, int? TotalCount = null)
{
    public static AppResult Ok(object? value = null, int? totalCount = null) => new(Outcome.Success, value, TotalCount: totalCount);
    public static AppResult Created(object value, object id) => new(Outcome.Created, value, id);
    public static AppResult NoContent() => new(Outcome.Empty);
    public static AppResult BadRequest(object? value = null) => new(Outcome.Invalid, value);
    public static AppResult NotFound(object? value = null) => new(Outcome.Missing, value);
    public static AppResult Conflict(object value) => new(Outcome.Conflict, value);
    public static AppResult Unauthorized(object? value = null) => new(Outcome.Unauthenticated, value);
    public static AppResult Forbidden(object value) => new(Outcome.Forbidden, value);
    public static AppResult RateLimited(object value) => new(Outcome.RateLimited, value);
    public static AppResult Unavailable(object value) => new(Outcome.Unavailable, value);
}

public sealed record Page<T>(IReadOnlyList<T> Items, int TotalCount);

public interface ITransaction : IAsyncDisposable { Task CommitAsync(); }
public interface IUnitOfWork
{
    Task<ITransaction> BeginAsync();
    Task SaveAsync();
    Task LockAsync(string resource);
}
