using MateHR.Application.Users.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace MateHR.Application.Users.Interfaces
{
    public interface IUpdateUser
    {
        Task<UserResponse> ExecuteAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default);

    }
}
