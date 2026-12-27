using Contracts.Results;

namespace Tests;

internal static class ServiceResultAssertions
{
    public static T ShouldSucceed<T>(this ServiceResult<T> result)
    {
        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));
        return result.Value!;
    }

    public static void ShouldSucceed(this ServiceResult result) =>
        Assert.True(result.IsSuccess, string.Join("; ", result.ErrorMessages));

    public static ServiceError ShouldFail<T>(this ServiceResult<T> result, string message)
    {
        Assert.False(result.IsSuccess);
        return Assert.Single(result.Errors, error => error.Message == message);
    }

    public static ServiceError ShouldFail(this ServiceResult result, string message)
    {
        Assert.False(result.IsSuccess);
        return Assert.Single(result.Errors, error => error.Message == message);
    }
}
