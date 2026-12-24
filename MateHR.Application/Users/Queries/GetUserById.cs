using AutoMapper;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Users.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace MateHR.Application.Users.Queries
{
    public class GetUserById : IGetUserById
    {
        private readonly IUserRepository _userRepository;
        private readonly IMapper _mapper;

        public GetUserById(IUserRepository userRepository, IMapper mapper)
        {
            _userRepository = userRepository;
            _mapper = mapper;
        }

        public async Task<UserResponse> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
            return _mapper.Map<UserResponse>(user);
        }
    }
}
