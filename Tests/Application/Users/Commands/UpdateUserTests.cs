using FluentAssertions;
using FluentValidation;
using MateHR.Application.Common.Interfaces;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Commands;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Application.Users.Validators;
using MateHR.Domain.Exceptions;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Tests.Application.Users.Commands
{
    public class UpdateUserTests
    {
        private static User ExistingUser(UserRole role = UserRole.Recruiter) => new(
            "Nicolás",
            "González",
            "nicolas.gonzalez@example.com",
            "hashed-password",
            role,
            role == UserRole.SuperAdmin ? null : Guid.NewGuid());

        private static UpdateUserRequest ValidRequest() => new()
        {
            FirstName = "Nicolás",
            LastName = "González",
            Email = "nicolas.gonzalez@example.com",
            Password = null
        };

        private static UpdateUser BuildCommand(
            Mock<IUserRepository> userRepository,
            Mock<IPasswordHasher> passwordHasher,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                passwordHasher.Object,
                stampValidator.Object,
                TestMapper.Create(),
                new UpdateUserRequestValidator());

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
        public async Task ValidData_UpdatesProfileAndPersists()
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            var request = ValidRequest();
            request.FirstName = " María ";
            request.LastName = " López ";

            var response = await BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            response.FirstName.Should().Be("María");
            response.LastName.Should().Be("López");
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()), Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
            passwordHasher.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task NewFreeEmail_ChecksUniquenessExcludingSelf()
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            userRepository
                .Setup(r => r.ExistsByEmailAsync("nuevo@example.com", user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            var request = ValidRequest();
            request.Email = "  NUEVO@Example.com ";

            var response = await BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            response.Email.Should().Be("nuevo@example.com");
            userRepository.Verify(
                r => r.ExistsByEmailAsync("nuevo@example.com", user.Id, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task EmailOfAnotherUser_ThrowsEmailAlreadyExistsException()
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            userRepository
                .Setup(r => r.ExistsByEmailAsync("otro@example.com", user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            var request = ValidRequest();
            request.Email = "otro@example.com";

            Func<Task> act = () => BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            await act.Should().ThrowAsync<EmailAlreadyExistsException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SameEmailWithDifferentCase_DoesNotCheckUniqueness()
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            var request = ValidRequest();
            request.Email = "NICOLAS.GONZALEZ@EXAMPLE.COM";

            var response = await BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            response.Email.Should().Be("nicolas.gonzalez@example.com");
            userRepository.Verify(
                r => r.ExistsByEmailAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task WithPassword_HashesAndChangesPassword()
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            passwordHasher.Setup(h => h.Hash("nuevaClave456")).Returns("new-hash");
            var request = ValidRequest();
            request.Password = "nuevaClave456";

            await BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            passwordHasher.Verify(h => h.Hash("nuevaClave456"), Times.Once);
            user.PasswordHash.Should().Be("new-hash");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task WithBlankPassword_DoesNotChangePassword(string? password)
        {
            var user = ExistingUser();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, user);
            var request = ValidRequest();
            request.Password = password;

            await BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            passwordHasher.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
            user.PasswordHash.Should().Be("hashed-password");
        }

        [Fact]
        public async Task TargetIsSuperAdmin_ThrowsUnauthorizedAccessException()
        {
            var superAdmin = ExistingUser(UserRole.SuperAdmin);
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            SetupExistingUser(userRepository, superAdmin);

            Func<Task> act = () => BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(superAdmin.Id, ValidRequest());

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task UnknownUser_ThrowsKeyNotFoundException()
        {
            var userId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            userRepository
                .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException());

            Func<Task> act = () => BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(userId, ValidRequest());

            await act.Should().ThrowAsync<KeyNotFoundException>();
        }

        [Theory]
        [InlineData("", "ok@example.com", null)]
        [InlineData("Ana", "sin-arroba", null)]
        [InlineData("Ana", "ok@example.com", "123")]
        public async Task InvalidRequest_ThrowsValidationException(
            string firstName, string email, string? password)
        {
            var userRepository = new Mock<IUserRepository>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();
            var request = new UpdateUserRequest
            {
                FirstName = firstName,
                LastName = "González",
                Email = email,
                Password = password
            };

            Func<Task> act = () => BuildCommand(userRepository, passwordHasher, stampValidator)
                .ExecuteAsync(Guid.NewGuid(), request);

            await act.Should().ThrowAsync<ValidationException>();
            userRepository.Verify(
                r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}