namespace RepairDesk.Api.Common;

public class Result<T>
{
    public bool IsSuccess { get; }
    public T? Value { get; }
    public ErrorType? ErrorType { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>>? ValidationErrors { get; }

    private Result(T result)
    {
        IsSuccess = true;
        Value = result;
    }

    private Result(ErrorType errorType)
    {
        IsSuccess = false;
        ErrorType = errorType;
    }

    private Result(Dictionary<string, List<string>> validationErrors)
    {
        IsSuccess = false;
        ValidationErrors = validationErrors.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)[.. pair.Value]
        ).AsReadOnly();
    }

    public static Result<T> Success(T value)
    {
        return new Result<T>(value);
    }

    public static Result<T> Failure(ErrorType errorType)
    {
        return new Result<T>(errorType);
    }

    public static Result<T> ValidationFailure(Dictionary<string, List<string>> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (errors.Count == 0 || errors.Any(pair =>
                string.IsNullOrWhiteSpace(pair.Key)
                || pair.Value is null
                || pair.Value.Count == 0
                || pair.Value.Any(string.IsNullOrWhiteSpace)))
        {
            throw new ArgumentException("Отсутствует описание проблемы валидации", nameof(errors));
        }

        return new Result<T>(errors);
    }
}
