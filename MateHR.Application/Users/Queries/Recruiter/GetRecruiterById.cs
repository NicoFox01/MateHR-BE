using AutoMapper;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Queries.Recruiter
{
    public class GetRecruiterById : IGetRecruiterById
    {
        private readonly IUserRepository _userRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IMapper _mapper;

        public GetRecruiterById(
            IUserRepository userRepository,
            ITenantContext tenantContext,
            IMapper mapper)
        {
            _userRepository = userRepository;
            _tenantContext = tenantContext;
            _mapper = mapper;
        }

        public async Task<UserResponse> ExecuteAsync(
            Guid recruiterId,
            CancellationToken cancellationToken = default)
        {
            var tenantId = _tenantContext.CurrentTenantId
                ?? throw new UnauthorizedAccessException("No hay un tenant activo en el contexto.");

            var user = await _userRepository.GetByIdAsync(recruiterId, cancellationToken);
            if (user.TenantId != tenantId || user.Role != UserRole.Recruiter)
            {
                throw new KeyNotFoundException($"No se encontro el recruiter con ID {recruiterId}.");
            }

            return _mapper.Map<UserResponse>(user);
        }
    }
}
