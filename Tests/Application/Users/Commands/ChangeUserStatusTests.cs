using FluentAssertions;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Commands;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Tests.Application.Users.Commands
{
    public class ChangeUserStatusTests
    {
        private static User Recruiter() => new(
            "Ana", "Pérez", "ana@x.com", "hash", UserRole.Recruiter, Guid.NewGuid());

        private static ChangeUserStatus BuildCommand(
            Mock<IUserRepository> userRepository,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                stampValidator.Object,
                TestMapper.Create());

        private static void SetupExistingUser(Mock<IUserRepository> repository, User user)
        {
            repository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            repository
                .Setup(r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
        }

        [Fact]
        public async Task Deactivate_ActiveUser_PersistsAndInvalidatesStamp()
        {
            var user = Recruiter();
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);

            var response = await BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(user.Id, new ChangeUserStatusDto { IsActive = false });

            response.IsActive.Should().BeFalse();
            user.IsActive.Should().BeFalse();
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()), Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
        }

        [Fact]
        public async Task Activate_InactiveUser_PersistsAndInvalidatesStamp()
        {
            var user = Recruiter();
            user.Deactivate(DateTimeOffset.UtcNow);
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);

            var response = await BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(user.Id, new ChangeUserStatusDto { IsActive = true });

            response.IsActive.Should().BeTrue();
            user.IsActive.Should().BeTrue();
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()), Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
        }

        [Fact]
        public async Task AlreadyInTargetState_IsIdempotent()
        {
            var user = Recruiter();
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);

            Func<Task<UserResponse>> act = () => BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(user.Id, new ChangeUserStatusDto { IsActive = true });

            var response = await act.Should().NotThrowAsync();
            response.Subject.IsActive.Should().BeTrue();
        }

        [Fact]
        public async Task UnknownUser_ThrowsKeyNotFoundException()
        {
            var userId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            userRepository
                .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException());

            Func<Task> act = () => BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(userId, new ChangeUserStatusDto { IsActive = false });

            await act.Should().ThrowAsync<KeyNotFoundException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task TargetIsSuperAdmin_ThrowsUnauthorizedAccessException()
        {
            var superAdmin = new User("Root", "Admin", "root@matehr.com", "hash", UserRole.SuperAdmin, null);
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, superAdmin);

            Func<Task> act = () => BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(superAdmin.Id, new ChangeUserStatusDto { IsActive = false });

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
            stampValidator.Verify(v => v.Invalidate(It.IsAny<Guid>()), Times.Never);
        }

        [Fact]
        public async Task TargetIsAdmin_Works()
        {
            var admin = new User("Eva", "Gómez", "eva@x.com", "hash", UserRole.Admin, Guid.NewGuid());
            var userRepository = new Mock<IUserRepository>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, admin);

            var response = await BuildCommand(userRepository, stampValidator)
                .ExecuteAsync(admin.Id, new ChangeUserStatusDto { IsActive = false });

            response.IsActive.Should().BeFalse();
        }
    }
}