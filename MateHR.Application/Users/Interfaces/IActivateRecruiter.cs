using MateHR.Application.Users.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace MateHR.Application.Users.Interfaces
{
    public interface IActivateRecruiter
    {
        Task<UserResponse> ExecuteAsync(Guid recruiterId, CancellationToken cancellationToken = default);
    }
}
