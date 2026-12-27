using Jobs.Domain.Entities;

namespace Jobs.Domain.Interfaces;

public interface IJobProcessor
{
    JobType JobType { get; }
    Task RunAsync(CancellationToken cancellationToken);
}
