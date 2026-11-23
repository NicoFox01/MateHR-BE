using MateHR.Application.Users.DTOs;


namespace MateHR.Application.Users.Interfaces
{
    public interface ICreateRecruiter
    {
        Task<UserResponse> ExecuteAsync(CreateRecruiterDto request, CancellationToken cancellationToken = default);
    }
}
