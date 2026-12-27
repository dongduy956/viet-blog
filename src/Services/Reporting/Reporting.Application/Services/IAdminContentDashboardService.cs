using Contracts.Protos.Post;
using Contracts.Results;

namespace Reporting.Application.Services;

public interface IAdminContentDashboardService
{
    Task<ServiceResult<AdminContentDashboard>> GetAsync(
        AdminContentDashboardQuery request,
        CancellationToken cancellationToken = default);
}
