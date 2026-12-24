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
    public class CreateRecruiterTests
    {
        private static CreateRecruiter BuildCommand(
            Mock<IUserRepository> userRepository,
            Mock<ITenantContext> tenantContext,
            Mock<IPasswordHasher> passwordHasher,
            Mock<IUserSecurityStampValidator> stampValidator) => new(
                userRepository.Object,
                tenantContext.Object,
                passwordHasher.Object,
                stampValidator.Object,
                TestMapper.Create(),
                new CreateRecruiterDtoValidator());

        [Fact]
        public async Task ExecuteAsync_ValidRequest_CreatesRecruiterForTenantAndInvalidatesStamp()
        {
            var tenantId = Guid.NewGuid();
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            User? captured = null;
            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(tenantId);
            userRepository
                .Setup(r => r.ExistsByEmailAsync("nueva@acme.com", It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            passwordHasher.Setup(h => h.Hash("secreta123")).Returns("hash-abc");
            userRepository
                .Setup(r => r.CreateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User user, CancellationToken _) =>
                {
                    captured = user;
                    return user;
                });

            var response = await BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(new CreateRecruiterDto
                {
                    FirstName = "  Ana  ",
                    LastName = "  Pérez  ",
                    Email = "  NUEVA@ACME.COM ",
                    Password = "secreta123"
                });

            captured.Should().NotBeNull();
            captured!.Role.Should().Be(UserRole.Recruiter);
            captured.TenantId.Should().Be(tenantId);
            captured.IsActive.Should().BeTrue();
            captured.FirstName.Should().Be("Ana");
            captured.LastName.Should().Be("Pérez");
            captured.Email.Should().Be("nueva@acme.com");
            captured.PasswordHash.Should().Be("hash-abc");
            captured.PasswordHash.Should().NotBe("secreta123");
            userRepository.Verify(
                r => r.CreateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Once);
            stampValidator.Verify(v => v.Invalidate(captured.Id), Times.Once);
            response.Id.Should().Be(captured.Id);
            response.Role.Should().Be(UserRole.Recruiter);
            response.TenantId.Should().Be(tenantId);
            response.Email.Should().Be("nueva@acme.com");
            response.IsActive.Should().BeTrue();
        }

        [Fact]
        public async Task ExecuteAsync_DuplicateEmail_ThrowsEmailAlreadyExistsException()
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns(Guid.NewGuid());
            userRepository
                .Setup(r => r.ExistsByEmailAsync("nueva@acme.com", It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(new CreateRecruiterDto
                {
                    FirstName = "Ana",
                    LastName = "Pérez",
                    Email = "  NUEVA@ACME.COM  ",
                    Password = "secreta123"
                });

            var exception = await act.Should().ThrowAsync<EmailAlreadyExistsException>();
            exception.Which.Email.Should().Be("nueva@acme.com");
            userRepository.Verify(
                r => r.CreateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()),
                Times.Never);
            passwordHasher.Verify(h => h.Hash(It.IsAny<string>()), Times.Never);
            stampValidator.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task ExecuteAsync_WithoutTenant_ThrowsUnauthorizedAccessException()
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            tenantContext.SetupGet(t => t.CurrentTenantId).Returns((Guid?)null);

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(new CreateRecruiterDto
                {
                    FirstName = "Ana",
                    LastName = "Pérez",
                    Email = "nueva@acme.com",
                    Password = "secreta123"
                });

            await act.Should().ThrowAsync<UnauthorizedAccessException>();
            userRepository.VerifyNoOtherCalls();
            passwordHasher.VerifyNoOtherCalls();
            stampValidator.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("", "Pérez", "nueva@acme.com", "secreta123")]
        [InlineData("Ana", "", "nueva@acme.com", "secreta123")]
        [InlineData("Ana", "Pérez", "no-es-email", "secreta123")]
        [InlineData("Ana", "Pérez", "nueva@acme.com", "123")]
        public async Task ExecuteAsync_InvalidDto_ThrowsValidationExceptionAndSkipsDependencies(
            string firstName,
            string lastName,
            string email,
            string password)
        {
            var userRepository = new Mock<IUserRepository>();
            var tenantContext = new Mock<ITenantContext>();
            var passwordHasher = new Mock<IPasswordHasher>();
            var stampValidator = new Mock<IUserSecurityStampValidator>();

            Func<Task> act = () => BuildCommand(userRepository, tenantContext, passwordHasher, stampValidator)
                .ExecuteAsync(new CreateRecruiterDto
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
