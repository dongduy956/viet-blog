namespace Auth.Domain.Interfaces;

public interface ILoginOtpStore
{
    Task StoreAsync(long userId, string code, TimeSpan lifetime, CancellationToken cancellationToken = default);
    Task<bool> ConsumeAsync(long userId, string code, CancellationToken cancellationToken = default);
}
