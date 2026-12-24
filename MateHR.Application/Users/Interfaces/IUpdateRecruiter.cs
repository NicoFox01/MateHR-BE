using MateHR.Application.Users.DTOs;

namespace MateHR.Application.Users.Interfaces
{
    public interface IUpdateRecruiter
    {
        Task<UserResponse> ExecuteAsync(Guid recruiterId, UpdateRecruiterDto request, CancellationToken cancellationToken = default);
    }
}
