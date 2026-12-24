using FluentAssertions;
using FluentValidation;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Queries;
using MateHR.Application.Users.Validators;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Tests.Application.Users.Queries
{
    public class GetUsersTests
    {
        private static GetUsers BuildQuery(Mock<IUserRepository> userRepository) => new(
            userRepository.Object,
            TestMapper.Create(),
            new GetUsersRequestValidator());

        [Fact]
        public async Task ExecuteAsync_WithTenantAndRole_ForwardsFiltersToRepository()
        {
            var tenantId = Guid.NewGuid();
            IReadOnlyList<User> users = new List<User>
            {
                new("Ana", "Pérez", "ana@x.com", "hash", UserRole.Recruiter, tenantId)
            };
            var userRepository = new Mock<IUserRepository>();
            userRepository
                .Setup(r => r.GetUsersAsync(tenantId, UserRole.Recruiter, It.IsAny<CancellationToken>()))
                .ReturnsAsync(users);

            var response = await BuildQuery(userRepository)
                .ExecuteAsync(new GetUsersRequest { TenantId = tenantId, Role = UserRole.Recruiter });

            userRepository.Verify(
                r => r.GetUsersAsync(tenantId, UserRole.Recruiter, It.IsAny<CancellationToken>()),
                Times.Once);
            response.Should().HaveCount(1);
            response[0].Email.Should().Be("ana@x.com");
            response[0].TenantId.Should().Be(tenantId);
        }

        [Fact]
        public async Task ExecuteAsync_WithoutFilters_PassesNulls()
        {
            var userRepository = new Mock<IUserRepository>();
            userRepository
                .Setup(r => r.GetUsersAsync(null, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<User>());

            var response = await BuildQuery(userRepository)
                .ExecuteAsync(new GetUsersRequest());

            userRepository.Verify(
                r => r.GetUsersAsync(null, null, It.IsAny<CancellationToken>()),
                Times.Once);
            response.Should().BeEmpty();
        }

        [Fact]
        public async Task ExecuteAsync_EmptyTenantId_ThrowsValidationExceptionAndDoesNotCallRepository()
        {
            var userRepository = new Mock<IUserRepository>();

            Func<Task> act = () => BuildQuery(userRepository)
                .ExecuteAsync(new GetUsersRequest { TenantId = Guid.Empty });

            await act.Should().ThrowAsync<ValidationException>();
            userRepository.Verify(
                r => r.GetUsersAsync(It.IsAny<Guid?>(), It.IsAny<UserRole?>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task ExecuteAsync_UndefinedRole_ThrowsValidationExceptionAndDoesNotCallRepository()
        {
            var userRepository = new Mock<IUserRepository>();

            Func<Task> act = () => BuildQuery(userRepository)
                .ExecuteAsync(new GetUsersRequest { Role = (UserRole)99 });

            await act.Should().ThrowAsync<ValidationException>();
            userRepository.Verify(
                r => r.GetUsersAsync(It.IsAny<Guid?>(), It.IsAny<UserRole?>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}