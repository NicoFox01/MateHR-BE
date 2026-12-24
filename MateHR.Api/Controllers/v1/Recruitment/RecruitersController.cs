using MateHR.Api.Authorization;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MateHR.Application.Users.DTOs;

namespace MateHR.Api.Controllers.v1.Recruitment
{
    [ApiController]
    [Route("api/v1/recruitment/recruiters")]
    [Produces("application/json")]
    [Authorize(Policy = AuthPolicies.RequireRecruiter)]
    public class RecruitersController : ControllerBase
    {
        private readonly ICreateRecruiter _createRecruiter;
        private readonly IUpdateRecruiter _updateRecruiter;
        private readonly IGetRecruiterById _getRecruiterById;
        private readonly IGetRecruiters _getRecruiters;
        private readonly IActivateRecruiter _activateRecruiter;
        private readonly IDeactivateRecruiter _deactivateRecruiter;

        public RecruitersController(
            ICreateRecruiter createRecruiter,
            IUpdateRecruiter updateRecruiter,
            IGetRecruiterById getRecruiterById,
            IGetRecruiters getRecruiters,
            IActivateRecruiter activateRecruiter,
            IDeactivateRecruiter deactivateRecruiter)
        {
            _createRecruiter = createRecruiter;
            _updateRecruiter = updateRecruiter;
            _getRecruiterById = getRecruiterById;
            _getRecruiters = getRecruiters;
            _activateRecruiter = activateRecruiter;
            _deactivateRecruiter = deactivateRecruiter;
        }
        private Guid? GetUserIdFromClaims()
        {
            var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == AuthClaims.UserId);
            if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
            {
                return userId;
            }
            return null;
        }
        private bool IsUserAdmin()
        {
            return User.IsInRole(AuthPolicies.AdminRole);
        }
        [HttpGet]
        [ProducesResponseType(typeof(PagedResult<UserResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<PagedResult<UserResponse>>> GetAll(
               [FromQuery] GetRecruitersRequest request,
                CancellationToken cancellationToken)
        {
            if (!IsUserAdmin())
            {
                request.IncludeInactive = false;
            }

            var recruiters = await _getRecruiters.ExecuteAsync(request, cancellationToken);
            return Ok(recruiters);
        }
        [HttpGet("{id:guid}")]
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserResponse>> GetById(
            [FromRoute] Guid id,
            CancellationToken cancellationToken)
        {
            var recruiter = await _getRecruiterById.ExecuteAsync(id, cancellationToken);
            if (!recruiter.IsActive && !IsUserAdmin())
            {
                return NotFound();
            }

            return Ok(recruiter);
        }

        [Authorize(Policy = AuthPolicies.RequireTenantAdmin)]
        [HttpPost]
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<UserResponse>> Create(
            [FromBody] CreateRecruiterDto request,
            CancellationToken cancellationToken)
        {
            var created = await _createRecruiter.ExecuteAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id:guid}")]
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<UserResponse>> Update(
            [FromRoute] Guid id,
            [FromBody] UpdateRecruiterDto request,
            CancellationToken cancellationToken)
        {
            if (!IsUserAdmin() && GetUserIdFromClaims() != id)
            {
                return Forbid();
            }

            var updated = await _updateRecruiter.ExecuteAsync(id, request, cancellationToken);
            return Ok(updated);
        }

        [Authorize(Policy = AuthPolicies.RequireTenantAdmin)]
        [HttpPatch("{id:guid}/activate")]
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserResponse>> Activate(
            [FromRoute] Guid id,
            CancellationToken cancellationToken)
        {
            var recruiter = await _activateRecruiter.ExecuteAsync(id, cancellationToken);
            return Ok(recruiter);
        }

        [Authorize(Policy = AuthPolicies.RequireTenantAdmin)]
        [HttpPatch("{id:guid}/deactivate")]
        [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<UserResponse>> Deactivate(
            [FromRoute] Guid id,
            CancellationToken cancellationToken)
        {
            var recruiter = await _deactivateRecruiter.ExecuteAsync(id, cancellationToken);
            return Ok(recruiter);
        }


    }
}
