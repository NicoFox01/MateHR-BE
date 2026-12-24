using FluentAssertions;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Interfaces;
using MateHR.Application.Users.Queries.Recruiter;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Application.Tests.Users.Recruiters
{
    public class GetRecruiterTests
    {
        private static User Recruiter(
            Guid tenantId,
            UserRole role = UserRole.Recruiter) => new(
                "Ana",
                "Pérez",
                "ana@x.com",
                "hash",
                role,
                tenantId);

        private static GetRecruiterById BuildQuery(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext) => new(
                userRepository.Object,
                tenantContext.Object,
                TestMapper.Create());

        [Fact]
        public async Task ExecuteAsync_RecruiterInTenant_ReturnsMappedResponse()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var response = await BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(user.Id);

            response.Id.Should().Be(user.Id);
            response.Email.Should().Be("ana@x.com");
            response.Role.Should().Be(UserRole.Recruiter);
            response.TenantId.Should().Be(tenantId);
        }

        [Theory]
        [InlineData("missing")]
        [InlineData("tenant")]
        [InlineData("role")]
        public async Task ExecuteAsync_InvalidRecruiter_ThrowsKeyNotFoundException(string scenario)
        {
            var tenantId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            var targetId = Guid.NewGuid();
            if (scenario == "missing")
            {
                userRepository
                    .Setup(r => r.GetByIdAsync(targetId, It.IsAny<CancellationToken>()))
                    .ThrowsAsync(new KeyNotFoundException());
            }
            else
            {
                var user = scenario == "tenant"
                    ? Recruiter(Guid.NewGuid())
                    : Recruiter(tenantId, UserRole.Admin);
                targetId = user.Id;
                userRepository
                    .Setup(r => r.GetByIdAsync(targetId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(user);
            }

            Func<Task> act = () => BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(targetId);

            await act.Should().ThrowAsync<KeyNotFoundException>();
        }

        [Fact]
        public async Task ExecuteAsync_WithoutTenant_ThrowsUnauthorizedAccessException()
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();

            Func<Task> act = () => BuildQuery(userRepository, tenantContext)
                .ExecuteAsync(Guid.NewGuid());

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.VerifyNoOtherCalls();
        }
    }
}
