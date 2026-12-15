namespace TabletopMuster.Services;

/// <summary>Outcome of a service call. Errors are keyed by form field ("" = whole form).</summary>
public class ServiceResult
{
    public bool NotFound { get; init; }
    public List<(string Key, string Message)> Errors { get; } = new();
    public bool Succeeded => !NotFound && Errors.Count == 0;

    public ServiceResult AddError(string key, string message)
    {
        Errors.Add((key, message));
        return this;
    }

    public static ServiceResult<T> Ok<T>(T value) => new() { Value = value };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Value { get; init; }

    public static ServiceResult<T> Missing() => new() { NotFound = true };

    public static ServiceResult<T> Fail(string key, string message)
    {
        var r = new ServiceResult<T>();
        r.AddError(key, message);
        return r;
    }
}
