using Contracts.Persistence;
using Media.Domain.Interfaces;

namespace Media.Infrastructure.Persistence;

public class MediaUnitOfWork : UnitOfWork<MediaDbContext>, IMediaUnitOfWork
{
    public MediaUnitOfWork(MediaDbContext context, IMediaFileRepository mediaFiles) : base(context)
    {
        MediaFiles = mediaFiles;
    }

    public IMediaFileRepository MediaFiles { get; }
}
