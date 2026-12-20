using System.Text.Json.Serialization;

namespace ACST.Shared;

public enum ErrorType
{
    None = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
    Failure = 6,
    SystemError = 7
}

public class Result
{
    public bool IsSuccess { get; init; }
    public string Message { get; init; }
    public ErrorType ErrorType { get; init; }
    public bool IsFailure => !IsSuccess;

    [JsonConstructor]
    public Result(bool isSuccess, string message, ErrorType errorType = ErrorType.None)
    {
        IsSuccess = isSuccess;
        Message = message;
        ErrorType = errorType;
    }

    public static Result Success(string message = "Success") => new(true, message, ErrorType.None);
    public static Result Failure(string message, ErrorType errorType = ErrorType.Failure) => new(false, message, errorType);
    public static Result Validation(string message) => new(false, message, ErrorType.Validation);
    public static Result NotFound(string message) => new(false, message, ErrorType.NotFound);
    public static Result Conflict(string message) => new(false, message, ErrorType.Conflict);
    public static Result Unauthorized(string message) => new(false, message, ErrorType.Unauthorized);
    public static Result SystemError(string message) => new(false, message, ErrorType.SystemError);
}

public class Result<T> : Result
{
    public T? Data { get; init; }

    [JsonConstructor]
    public Result(bool isSuccess, string message, T? data, ErrorType errorType = ErrorType.None)
        : base(isSuccess, message, errorType)
    {
        Data = data;
    }

    public static Result<T> Success(T data, string message = "Success") => new(true, message, data, ErrorType.None);
    public new static Result<T> Failure(string message, ErrorType errorType = ErrorType.Failure) => new(false, message, default, errorType);
    public new static Result<T> Validation(string message) => new(false, message, default, ErrorType.Validation);
    public new static Result<T> NotFound(string message) => new(false, message, default, ErrorType.NotFound);
    public new static Result<T> Conflict(string message) => new(false, message, default, ErrorType.Conflict);
    public new static Result<T> Unauthorized(string message) => new(false, message, default, ErrorType.Unauthorized);
    public new static Result<T> SystemError(string message) => new(false, message, default, ErrorType.SystemError);
}
