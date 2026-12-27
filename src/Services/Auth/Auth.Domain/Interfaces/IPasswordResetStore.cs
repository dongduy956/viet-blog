namespace Auth.Domain.Interfaces;

public interface IPasswordResetStore
{
    Task StoreAsync(long userId, string email, string token, string code, TimeSpan lifetime, CancellationToken cancellationToken = default);
    Task<long?> ConsumeByTokenAsync(string token, CancellationToken cancellationToken = default);
    Task<long?> ConsumeByCodeAsync(string email, string code, CancellationToken cancellationToken = default);
}
