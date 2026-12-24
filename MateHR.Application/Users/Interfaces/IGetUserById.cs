using MateHR.Application.Users.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace MateHR.Application.Users.Interfaces
{
    public interface IGetUserById
    {
        Task<UserResponse> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default);

    }
}
