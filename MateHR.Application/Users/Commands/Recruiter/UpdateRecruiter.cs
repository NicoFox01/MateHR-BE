using AutoMapper;
using FluentValidation;
using MateHR.Application.Common.Interfaces;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Exceptions;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Commands.Recruiter
{
    public class UpdateRecruiter : IUpdateRecruiter
    {
        private readonly IUserRepository _userRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IUserSecurityStampValidator _stampValidator;
        private readonly IMapper _mapper;
        private readonly IValidator<UpdateRecruiterDto> _validator;

        public UpdateRecruiter(
            IUserRepository userRepository,
            ITenantContext tenantContext,
            IPasswordHasher passwordHasher,
            IUserSecurityStampValidator stampValidator,
            IMapper mapper,
            IValidator<UpdateRecruiterDto> validator)
        {
            _userRepository = userRepository;
            _tenantContext = tenantContext;
            _passwordHasher = passwordHasher;
            _stampValidator = stampValidator;
            _mapper = mapper;
            _validator = validator;
        }

        public async Task<UserResponse> ExecuteAsync(
            Guid recruiterId,
            UpdateRecruiterDto request,
            CancellationToken cancellationToken = default)
        {
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var tenantId = _tenantContext.CurrentTenantId
                ?? throw new UnauthorizedAccessException("No hay un tenant activo en el contexto.");

            var user = await _userRepository.GetByIdAsync(recruiterId, cancellationToken);
            if (user.TenantId != tenantId || user.Role != UserRole.Recruiter)
            {
                throw new KeyNotFoundException($"No se encontro el recruiter con ID {recruiterId}.");
            }

            var email = request.Email.Trim().ToLowerInvariant();
            if (email != user.Email
                && await _userRepository.ExistsByEmailAsync(email, user.Id, cancellationToken))
            {
                throw new EmailAlreadyExistsException(email);
            }

            user.UpdateProfile(request.FirstName, request.LastName, email);

            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                user.ChangePassword(_passwordHasher.Hash(request.Password));
            }

            var updated = await _userRepository.UpdateUserAsync(user, cancellationToken);

            _stampValidator.Invalidate(updated.Id);

            return _mapper.Map<UserResponse>(updated);
        }
    }
}
