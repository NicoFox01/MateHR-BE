using AutoMapper;
using FluentValidation;
using MateHR.Application.Common.Interfaces;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Exceptions;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Commands.Recruiter
{
    public class CreateRecruiter : ICreateRecruiter
    {
        private readonly IUserRepository _userRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IUserSecurityStampValidator _stampValidator;
        private readonly IMapper _mapper;
        private readonly IValidator<CreateRecruiterDto> _validator;

        public CreateRecruiter(
            IUserRepository userRepository,
            ITenantContext tenantContext,
            IPasswordHasher passwordHasher,
            IUserSecurityStampValidator stampValidator,
            IMapper mapper,
            IValidator<CreateRecruiterDto> validator)
        {
            _userRepository = userRepository;
            _tenantContext = tenantContext;
            _passwordHasher = passwordHasher;
            _stampValidator = stampValidator;
            _mapper = mapper;
            _validator = validator;
        }

        public async Task<UserResponse> ExecuteAsync(
            CreateRecruiterDto request,
            CancellationToken cancellationToken = default)
        {
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var tenantId = _tenantContext.CurrentTenantId
                ?? throw new UnauthorizedAccessException("No hay un tenant activo en el contexto.");

            var email = request.Email.Trim().ToLowerInvariant();

            if (await _userRepository.ExistsByEmailAsync(email, cancellationToken))
            {
                throw new EmailAlreadyExistsException(email);
            }

            var user = new User(
                request.FirstName,
                request.LastName,
                email,
                _passwordHasher.Hash(request.Password),
                UserRole.Recruiter,
                tenantId);

            var created = await _userRepository.CreateUserAsync(user, cancellationToken);

            _stampValidator.Invalidate(created.Id);

            return _mapper.Map<UserResponse>(created);
        }
    }
}
