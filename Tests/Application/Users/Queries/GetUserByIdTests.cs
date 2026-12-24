using FluentAssertions;
using MateHR.Application.Tests.Common;
using MateHR.Application.Users.Queries;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Domain.Users.Interfaces;
using Moq;

namespace MateHR.Tests.Application.Users.Queries
{
    public class GetUserByIdTests
    {
        [Fact]
        public async Task ExecuteAsync_ExistingUser_ReturnsMappedResponse()
        {
            var user = new User("Ana", "Pérez", "ana@acme.com", "hash", UserRole.Admin, Guid.NewGuid());
            var repository = new Mock<IUserRepository>();
            repository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var response = await new GetUserById(repository.Object, TestMapper.Create())
                .ExecuteAsync(user.Id);

            response.Id.Should().Be(user.Id);
            response.FirstName.Should().Be("Ana");
            response.LastName.Should().Be("Pérez");
            response.Email.Should().Be("ana@acme.com");
            response.Role.Should().Be(UserRole.Admin);
            response.TenantId.Should().Be(user.TenantId);
            response.IsActive.Should().BeTrue();
        }

        [Fact]
        public async Task ExecuteAsync_SuperAdminWithoutTenant_ReturnsNullTenantId()
        {
            var user = new User("Root", "Admin", "root@matehr.com", "hash", UserRole.SuperAdmin, null);
            var repository = new Mock<IUserRepository>();
            repository
                .Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var response = await new GetUserById(repository.Object, TestMapper.Create())
                .ExecuteAsync(user.Id);

            response.Role.Should().Be(UserRole.SuperAdmin);
            response.TenantId.Should().BeNull();
        }

        [Fact]
        public async Task ExecuteAsync_UnknownId_ThrowsKeyNotFoundException()
        {
            var userId = Guid.NewGuid();
            var repository = new Mock<IUserRepository>();
            repository
                .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException());

            Func<Task> act = () => new GetUserById(repository.Object, TestMapper.Create())
                .ExecuteAsync(userId);

            await act.Should().ThrowAsync<KeyNotFoundException>();
        }
    }
}