using AutoMapper;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Commands.Recruiter
{
    public class DeactivateRecruiter : IDeactivateRecruiter
    {
        private readonly IUserRepository _userRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IUserSecurityStampValidator _stampValidator;
        private readonly IMapper _mapper;

        public DeactivateRecruiter(
            IUserRepository userRepository,
            ITenantContext tenantContext,
            IUserSecurityStampValidator stampValidator,
            IMapper mapper)
        {
            _userRepository = userRepository;
            _tenantContext = tenantContext;
            _stampValidator = stampValidator;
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

            if (user.IsActive)
            {
                user.Deactivate(DateTimeOffset.UtcNow);
                var updated = await _userRepository.UpdateUserAsync(user, cancellationToken);
                _stampValidator.Invalidate(updated.Id);
                return _mapper.Map<UserResponse>(updated);
            }

            return _mapper.Map<UserResponse>(user);
        }
    }
}
