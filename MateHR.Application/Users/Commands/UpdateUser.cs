using AutoMapper;
using FluentValidation;
using MateHR.Application.Common.Interfaces;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Exceptions;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Commands
{
    public class UpdateUser : IUpdateUser
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IUserSecurityStampValidator _stampValidator;
        private readonly IMapper _mapper;
        private readonly IValidator<UpdateUserRequest> _validator;

        public UpdateUser(
            IUserRepository userRepository,
            IPasswordHasher passwordHasher,
            IUserSecurityStampValidator stampValidator,
            IMapper mapper,
            IValidator<UpdateUserRequest> validator)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _stampValidator = stampValidator;
            _mapper = mapper;
            _validator = validator;
        }

        public async Task<UserResponse> ExecuteAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
        {
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }
            var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
            if (user.Role == UserRole.SuperAdmin)
            {
                throw new UnauthorizedAccessException("No se puede actualizar un superadmin.");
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