using MateHR.Application.Users.DTOs;
using MateHR.Domain.Common;

namespace MateHR.Application.Users.Interfaces
{
    public interface IGetRecruiters
    {
        Task<PagedResult<UserResponse>> ExecuteAsync(GetRecruitersRequest request, CancellationToken cancellationToken = default);
    }
}
