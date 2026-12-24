using AutoMapper;
using MateHR.Application.Users.DTOs;
using MateHR.Domain.Common;
using MateHR.Domain.Users.Entities;

namespace MateHR.Application.Users.Mappings
{
    public class UserMapping : Profile
    {
        public UserMapping()
        {
            CreateMap<User, UserResponse>();
            CreateMap<PagedResult<User>, PagedResult<UserResponse>>();
        }
    }
}
