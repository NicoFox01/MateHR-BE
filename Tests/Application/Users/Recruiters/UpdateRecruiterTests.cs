using FluentAssertions;
using FluentValidation;
using MateHR.Application.Common.Interfaces;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Commands.Recruiter;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Interfaces;
using MateHR.Application.Users.Validators;
using MateHR.Domain.Exceptions;
using MateHR.Domain.Tenants.Interfaces;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Application.Tests.Users.Recruiters
{
    public class UpdateRecruiterTests
    {
        private static User Recruiter(
            Guid tenantId,
            string email = "ana@x.com",
            UserRole role = UserRole.Recruiter) => new(
                "Ana",
                "Pérez",
                email,
                "hash",
                role,
                tenantId);

        private static UpdateRecruiterDto ValidDto() => new()
        {
            FirstName = " Ana ",
            LastName = " Pérez ",
            Email = "ana@x.com",
            Password = null
        };

        private static UpdateRecruiter BuildCommand(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext,
            Mock<IPasswordHasher> passwordHasher,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                tenantContext.Object,
                passwordHasher.Object,
                stampValidator.Object,
                TestMapper.Create(),
                new UpdateRecruiterDtoValidator());

        [Fact]
        public async Task ExecuteAsync_ValidRequestWithoutEmailChangeOrPassword_UpdatesProfileAndInvalidatesStamp()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            userRepository
                .Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User updated, CancellationToken _) => updated);

            var response = await BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, ValidDto());

            user.FirstName.Should().Be("Ana");
            user.LastName.Should().Be("Pérez");
            user.Email.Should().Be("ana@x.com");
            user.SecurityStamp.Should().Be(originalStamp);
            userRepository.Verify(
                r => r.ExistsByEmailAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
                Times.Never);
            passwordHasher.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
            response.Id.Should().Be(user.Id);
            response.Email.Should().Be("ana@x.com");
            response.FirstName.Should().Be("Ana");
        }

        [Fact]
        public async Task ExecuteAsync_EmailChangedToFreeEmail_ExcludesSelfAndRotatesStamp()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var request = ValidDto();
            request.Email = "  NUEVA@X.COM  ";
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            userRepository
                .Setup(r => r.ExistsByEmailAsync("nueva@x.com", user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            userRepository
                .Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User updated, CancellationToken _) => updated);

            var response = await BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            user.Email.Should().Be("nueva@x.com");
            user.SecurityStamp.Should().NotBe(originalStamp);
            userRepository.Verify(
                r => r.ExistsByEmailAsync("nueva@x.com", user.Id, It.IsAny<CancellationToken>()),
                Times.Once);
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
            response.Email.Should().Be("nueva@x.com");
        }

        [Fact]
        public async Task ExecuteAsync_DuplicateEmail_ThrowsEmailAlreadyExistsExceptionAndDoesNotPersist()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var request = ValidDto();
            request.Email = "otra@x.com";
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            userRepository
                .Setup(r => r.ExistsByEmailAsync("otra@x.com", user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            var exception = await act.Should().ThrowAsync<EmailAlreadyExistsException>();
            exception.Which.Email.Should().Be("otra@x.com");
            user.Email.Should().Be("ana@x.com");
            user.SecurityStamp.Should().Be(originalStamp);
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            passwordHasher.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_WithPassword_HashesPasswordAndRotatesStamp()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId);
            var originalStamp = user.SecurityStamp;
            var request = ValidDto();
            request.Password = "secreta123";
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);
            passwordHasher.Setup(h => h.Hash("secreta123")).Returns("hash-nuevo");
            userRepository
                .Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User updated, CancellationToken _) => updated);

            await BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, request);

            user.PasswordHash.Should().Be("hash-nuevo");
            user.PasswordHash.Should().NotBe("secreta123");
            user.SecurityStamp.Should().NotBe(originalStamp);
            passwordHasher.Verify(h => h.Hash("secreta123"), Times.Once);
            userRepository.Verify(
                r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(user.Id), Times.Once);
        }

        [Fact]
        public async Task ExecuteAsync_UnknownId_ThrowsKeyNotFoundException()
        {
            var unknownId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(Guid.NewGuid());
            userRepository
                .Setup(r => r.GetByIdAsync(unknownId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException());

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(unknownId, ValidDto());

            await act.Should().ThrowAsync<KeyNotFoundException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_UserFromAnotherTenant_ThrowsKeyNotFoundException()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(Guid.NewGuid());
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, ValidDto());

            await act.Should().ThrowAsync<KeyNotFoundException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_UserWithAnotherRole_ThrowsKeyNotFoundException()
        {
            var tenantId = Guid.NewGuid();
            var user = Recruiter(tenantId, role: UserRole.Admin);
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(user.Id, ValidDto());

            await act.Should().ThrowAsync<KeyNotFoundException>();
            userRepository.Verify(
                r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_WithoutTenant_ThrowsUnauthorizedAccessException()
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(Guid.NewGuid(), ValidDto());

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.VerifyNoOtherCalls();
            passwordHasher.VerifyNoOtherCalls();
            stampValidator.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("", "Pérez", "ana@x.com", null)]
        [InlineData("Ana", "", "ana@x.com", null)]
        [InlineData("Ana", "Pérez", "no-es-email", null)]
        [InlineData("Ana", "Pérez", "ana@x.com", "123")]
        public async Task ExecuteAsync_InvalidDto_ThrowsValidationExceptionAndSkipsDependencies(
            string firstName,
            string lastName,
            string email,
            string? password)
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(Guid.NewGuid(), new UpdateRecruiterDto
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    Password = password
                });

            await act.Should().ThrowAsync<ValidationException>();
            userRepository.VerifyNoOtherCalls();
            tenantContext.VerifyNoOtherCalls();
            passwordHasher.VerifyNoOtherCalls();
            stampValidator.VerifyNoOtherCalls();
        }
    }
}
