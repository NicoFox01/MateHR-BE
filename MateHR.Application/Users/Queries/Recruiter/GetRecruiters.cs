using AutoMapper;
using FluentValidation;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Common;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;

namespace MateHR.Application.Users.Queries.Recruiter
{
    public class GetRecruiters : IGetRecruiters
    {
        private readonly IUserRepository _userRepository;
        private readonly ITenantContext _tenantContext;
        private readonly IMapper _mapper;
        private readonly IValidator<GetRecruitersRequest> _validator;

        public GetRecruiters(
            IUserRepository userRepository,
            ITenantContext tenantContext,
            IMapper mapper,
            IValidator<GetRecruitersRequest> validator)
        {
            _userRepository = userRepository;
            _tenantContext = tenantContext;
            _mapper = mapper;
            _validator = validator;
        }

        public async Task<PagedResult<UserResponse>> ExecuteAsync(
            GetRecruitersRequest request,
            CancellationToken cancellationToken = default)
        {
            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var tenantId = _tenantContext.CurrentTenantId
                ?? throw new UnauthorizedAccessException("No hay un tenant activo en el contexto.");

            var result = await _userRepository.GetByTenantAndRolePagedAsync(
                tenantId,
                UserRole.Recruiter,
                request.Search,
                request.IncludeInactive,
                request.PageNumber,
                request.PageSize,
                cancellationToken);

            var paged = new PagedResult<User>(
                result.Items,
                request.PageNumber,
                request.PageSize,
                result.TotalCount);

            return _mapper.Map<PagedResult<UserResponse>>(paged);
        }
    }
}
