using FluentAssertions;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Commands.Recruiter;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Application.Tests.Users.Recruiters
{
    public class ActivateDeactivateRecruiterTests
    {
        private static User Recruiter(
            Guid tenantId,
            bool isActive = true,
            UserRole role = UserRole.Recruiter)
        {
            var user = new User("Ana", "Pérez", "ana@x.com", "hash", role, tenantId);
            if (!isActive)
            {
                user.Deactivate(DateTimeOffset.UtcNow);
            }

            return user;
        }

        private static ActivateRecruiter BuildActivate(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                tenantContext.Object,
                stampValidator.Object,
                TestMapper.Create());

        private static DeactivateRecruiter BuildDeactivate(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                tenantContext.Object,
                stampValidator.Object,
                TestMapper.Create());

        [Fact]
        public async Task ActivateAsync_InactiveRecruiter_ActivatesPersistsAndInvalidates()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId, isActive: false);
            var originalStamp = user.SecurityStamp;
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            userRepository
                .Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User updated, CancellationToken _) => updated);

            var response = await BuildActivate(userRepository, tenantContext, stampValidator)
                .ExecuteAsync(user.Id);

            user.IsActive.Should().BeTrue();
            user.SecurityStamp.Should().NotBe(originalStamp);
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
            response.IsActive.Should().BeTrue();
        }

        [Fact]
        public async Task ActivateAsync_AlreadyActiveRecruiter_IsIdempotent()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var response = await BuildActivate(userRepository, tenantContext, stampValidator)
                .ExecuteAsync(user.Id);

            user.IsActive.Should().BeTrue();
            user.SecurityStamp.Should().Be(originalStamp);
            response.IsActive.Should().BeTrue();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task DeactivateAsync_ActiveRecruiter_DeactivatesPersistsAndInvalidates()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            userRepository
                .Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User updated, CancellationToken _) => updated);

            var response = await BuildDeactivate(userRepository, tenantContext, stampValidator)
                .ExecuteAsync(user.Id);

            user.IsActive.Should().BeFalse();
            user.SecurityStamp.Should().NotBe(originalStamp);
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
            response.IsActive.Should().BeFalse();
        }

        [Fact]
        public async Task DeactivateAsync_AlreadyInactiveRecruiter_IsIdempotent()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId, isActive: false);
            var originalStamp = user.SecurityStamp;
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var response = await BuildDeactivate(userRepository, tenantContext, stampValidator)
                .ExecuteAsync(user.Id);

            user.IsActive.Should().BeFalse();
            user.SecurityStamp.Should().Be(originalStamp);
            response.IsActive.Should().BeFalse();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(true, "missing")]
        [InlineData(true, "tenant")]
        [InlineData(true, "role")]
        [InlineData(false, "missing")]
        [InlineData(false, "tenant")]
        [InlineData(false, "role")]
        public async Task ExecuteAsync_InvalidRecruiter_ThrowsKeyNotFoundException(bool activate, string scenario)
        {
            var tenantId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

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
                    : Recruiter(tenantId, role: UserRole.Admin);
                targetId = user.Id;
                userRepository
                    .Setup(r => r.GetByIdAsync(targetId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(user);
            }

            Func<Task> act = () => activate
                ? BuildActivate(userRepository, tenantContext, stampValidator).ExecuteAsync(targetId)
                : BuildDeactivate(userRepository, tenantContext, stampValidator).ExecuteAsync(targetId);

            await act.Should().ThrowAsync<KeyNotFoundException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ExecuteAsync_WithoutTenant_ThrowsUnauthorizedAccessException(bool activate)
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            Func<Task> act = () => activate
                ? BuildActivate(userRepository, tenantContext, stampValidator).ExecuteAsync(Guid.NewGuid())
                : BuildDeactivate(userRepository, tenantContext, stampValidator).ExecuteAsync(Guid.NewGuid());

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.VerifyNoOtherCalls();
            stampValidator.VerifyNoOtherCalls();
        }
    }
}
