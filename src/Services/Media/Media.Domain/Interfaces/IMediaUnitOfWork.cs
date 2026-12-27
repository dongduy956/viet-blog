using Contracts.Interfaces;
using Media.Domain.Interfaces;

namespace Media.Domain.Interfaces;

public interface IMediaUnitOfWork : IUnitOfWork
{
    IMediaFileRepository MediaFiles { get; }
}
