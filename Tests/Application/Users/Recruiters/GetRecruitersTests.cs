using FluentAssertions;
using FluentValidation;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Application.Users.Queries.Recruiter;
using MateHR.Application.Users.Validators;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Application.Tests.Users.Recruiters
{
    public class GetRecruitersTests
    {
        private static GetRecruiters BuildQuery(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext) => new(
                userRepository.Object,
                tenantContext.Object,
                TestMapper.Create(),
                new GetRecruitersRequestValidator());

        [Fact]
        public async Task ExecuteAsync_ValidRequest_ForwardsFiltersAndMapsPagedResult()
        {
            var tenantId = Guid.NewGuid();
            IReadOnlyList<User> users = new List<User>
            {
                new("Ana", "Pérez", "ana@x.com", "hash", UserRole.Recruiter, tenantId)
            };
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByTenantAndRolePagedAsync(
                    tenantId,
                    UserRole.Recruiter,
                    "ana",
                    false,
                    2,
                    10,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((users, 25));

            var response = await BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(new GetRecruitersRequest
                {
                    PageNumber = 2,
                    PageSize = 10,
                    Search = "ana",
                    IncludeInactive = false
                });

            userRepository.Verify(
                r => r.GetByTenantAndRolePagedAsync(
                    tenantId,
                    UserRole.Recruiter,
                    "ana",
                    false,
                    2,
                    10,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            response.PageNumber.Should().Be(2);
            response.PageSize.Should().Be(10);
            response.TotalCount.Should().Be(25);
            response.Items.Should().ContainSingle();
            response.Items[0].Email.Should().Be("ana@x.com");
        }

        [Theory]
        [InlineData(0, 20)]
        [InlineData(1, 0)]
        [InlineData(1, 101)]
        public async Task ExecuteAsync_InvalidPaging_ThrowsValidationExceptionAndSkipsRepository(
            int pageNumber,
            int pageSize)
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            Func<Task> act = () => BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(new GetRecruitersRequest
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize
                });

            await act.Should().ThrowAsync<ValidationException>();
            userRepository.VerifyNoOtherCalls();
            tenantContext.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_WithoutTenant_ThrowsUnauthorizedAccessException()
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            Func<Task> act = () => BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(new GetRecruitersRequest());

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.VerifyNoOtherCalls();
        }
    }
}
