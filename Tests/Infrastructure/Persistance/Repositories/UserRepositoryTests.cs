using FluentAssertions;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using MateHR.Infrastructure.Persistance;
using MateHR.Infrastructure.Persistance.Repositories;
using MateHR.Infrastructure.Tests.Common;

namespace MateHR.Infrastructure.Tests.Persistance.Repositories
{
    public class UserRepositoryTests
    {
        private static User CreateUser(
            string email = "ana@acme.com",
            string firstName = "Ana",
            string lastName = "Pérez",
            UserRole role = UserRole.Recruiter,
            Guid? tenantId = null) => new(
                firstName,
                lastName,
                email,
                "hash",
                role,
                tenantId ?? Guid.NewGuid());

        private static async Task SeedAsync(ApplicationDbContext context, params User[] users)
        {
            context.Users.AddRange(users);
            await context.SaveChangesAsync();
        }

        private static async Task<(Guid TenantA, Guid TenantB)> SeedTenantUsersAsync(ApplicationDbContext context)
        {
            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();
            var inactive = CreateUser("a3@x.com", "Carla", "Ruiz", UserRole.Recruiter, tenantA);
            inactive.Deactivate(DateTimeOffset.UtcNow);

            await SeedAsync(context,
                CreateUser("a1@x.com", "Ana", "Pérez", UserRole.Recruiter, tenantA),
                CreateUser("a2@x.com", "Beto", "López", UserRole.Recruiter, tenantA),
                inactive,
                CreateUser("a4@x.com", "Admin", "Gómez", UserRole.Admin, tenantA),
                CreateUser("b1@x.com", "Dana", "Soto", UserRole.Recruiter, tenantB));

            return (tenantA, tenantB);
        }

        [Fact]
        public async Task GetByIdAsync_ExistingUser_ReturnsUser()
        {
            using var context = InMemoryDbContextFactory.Create();
            var user = CreateUser();
            await SeedAsync(context, user);
            var repository = new UserRepository(context);

            var result = await repository.GetByIdAsync(user.Id);

            result.Id.Should().Be(user.Id);
            result.Email.Should().Be("ana@acme.com");
        }

        [Fact]
        public async Task GetByIdAsync_UnknownId_ThrowsKeyNotFoundException()
        {
            using var context = InMemoryDbContextFactory.Create();
            var repository = new UserRepository(context);
            var unknownId = Guid.NewGuid();

            Func<Task> act = () => repository.GetByIdAsync(unknownId);

            var exception = await act.Should().ThrowAsync<KeyNotFoundException>();
            exception.Which.Message.Should().Contain(unknownId.ToString());
        }

        [Fact]
        public async Task GetByEmailAsync_ExistingEmail_ReturnsUser()
        {
            using var context = InMemoryDbContextFactory.Create();
            await SeedAsync(context, CreateUser("ana@acme.com"));
            var repository = new UserRepository(context);

            var result = await repository.GetByEmailAsync("ana@acme.com");

            result.Should().NotBeNull();
            result!.Email.Should().Be("ana@acme.com");
        }

        [Fact]
        public async Task GetByEmailAsync_UnknownEmail_ReturnsNull()
        {
            using var context = InMemoryDbContextFactory.Create();
            var repository = new UserRepository(context);

            var result = await repository.GetByEmailAsync("no@existe.com");

            result.Should().BeNull();
        }

        [Fact]
        public async Task GetByEmailAsync_MixedCaseEmail_FindsUser()
        {
            using var context = InMemoryDbContextFactory.Create();
            await SeedAsync(context, CreateUser("ana@acme.com"));
            var repository = new UserRepository(context);

            var result = await repository.GetByEmailAsync("ANA@ACME.COM ");

            result.Should().NotBeNull();
            result!.Email.Should().Be("ana@acme.com");
        }

        [Fact]
        public async Task ExistsByEmailAsync_ExistingEmail_ReturnsTrue()
        {
            using var context = InMemoryDbContextFactory.Create();
            await SeedAsync(context, CreateUser("ana@acme.com"));
            var repository = new UserRepository(context);

            var result = await repository.ExistsByEmailAsync("ANA@ACME.COM");

            result.Should().BeTrue();
        }

        [Fact]
        public async Task ExistsByEmailAsync_UnknownEmail_ReturnsFalse()
        {
            using var context = InMemoryDbContextFactory.Create();
            var repository = new UserRepository(context);

            var result = await repository.ExistsByEmailAsync("no@existe.com");

            result.Should().BeFalse();
        }

        [Fact]
        public async Task CreateUserAsync_PersistsUser()
        {
            using var context = InMemoryDbContextFactory.Create();
            var repository = new UserRepository(context);
            var user = CreateUser();

            var created = await repository.CreateUserAsync(user);

            created.Id.Should().Be(user.Id);
            var reloaded = await repository.GetByIdAsync(user.Id);
            reloaded.Email.Should().Be("ana@acme.com");
            reloaded.Role.Should().Be(UserRole.Recruiter);
            reloaded.TenantId.Should().Be(user.TenantId);
        }

        [Fact]
        public async Task UpdateUserAsync_SetsUpdatedAt()
        {
            using var context = InMemoryDbContextFactory.Create();
            var user = CreateUser();
            await SeedAsync(context, user);
            var repository = new UserRepository(context);
            var tracked = await repository.GetByIdAsync(user.Id);
            tracked.RecordLogin(tracked.CreatedAt);

            var updated = await repository.UpdateUserAsync(tracked);

            updated.LastLoginAt.Should().Be(user.CreatedAt);
            updated.UpdatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
        }

        [Fact]
        public async Task ExistsByEmailAsync_WhitespaceAndDifferentCase_ReturnsTrue()
        {
            using var context = InMemoryDbContextFactory.Create();
            await SeedAsync(context, CreateUser("a@b.com"));
            var repository = new UserRepository(context);

            var result = await repository.ExistsByEmailAsync("  A@B.COM  ", Guid.NewGuid());

            result.Should().BeTrue();
        }

        [Fact]
        public async Task ExistsByEmailAsync_ExcludingSelf_ReturnsFalse()
        {
            using var context = InMemoryDbContextFactory.Create();
            var user = CreateUser("a@b.com");
            await SeedAsync(context, user);
            var repository = new UserRepository(context);

            var result = await repository.ExistsByEmailAsync("a@b.com", user.Id);

            result.Should().BeFalse();
        }

        [Fact]
        public async Task ExistsByEmailAsync_UnknownEmailWithExclude_ReturnsFalse()
        {
            using var context = InMemoryDbContextFactory.Create();
            var repository = new UserRepository(context);

            var result = await repository.ExistsByEmailAsync("x@y.com", Guid.NewGuid());

            result.Should().BeFalse();
        }

        [Fact]
        public async Task GetByTenantAndRolePagedAsync_DefaultFilters_ReturnsOnlyActiveRecruitersInTenant()
        {
            using var context = InMemoryDbContextFactory.Create();
            var (tenantA, _) = await SeedTenantUsersAsync(context);
            var repository = new UserRepository(context);

            var result = await repository.GetByTenantAndRolePagedAsync(tenantA, UserRole.Recruiter, null, false, 1, 10);

            result.Items.Should().HaveCount(2);
            result.TotalCount.Should().Be(2);
            result.Items.Should().OnlyContain(u =>
                u.TenantId == tenantA && u.Role == UserRole.Recruiter && u.IsActive);
            result.Items.Select(u => u.LastName).Should().ContainInOrder("López", "Pérez");
        }

        [Fact]
        public async Task GetByTenantAndRolePagedAsync_IncludeInactive_ReturnsAllRecruitersInTenant()
        {
            using var context = InMemoryDbContextFactory.Create();
            var (tenantA, _) = await SeedTenantUsersAsync(context);
            var repository = new UserRepository(context);

            var result = await repository.GetByTenantAndRolePagedAsync(tenantA, UserRole.Recruiter, null, true, 1, 10);

            result.Items.Should().HaveCount(3);
            result.TotalCount.Should().Be(3);
        }

        [Fact]
        public async Task GetByTenantAndRolePagedAsync_SecondPage_ReturnsOrderedSliceAndFullTotal()
        {
            using var context = InMemoryDbContextFactory.Create();
            var tenantId = Guid.NewGuid();
            await SeedAsync(context, Enumerable.Range(0, 25)
                .Select(i => CreateUser($"user{i:00}@x.com", "Ana", $"Apellido{i:00}", UserRole.Recruiter, tenantId))
                .ToArray());
            var repository = new UserRepository(context);

            var result = await repository.GetByTenantAndRolePagedAsync(tenantId, UserRole.Recruiter, null, false, 2, 10);

            result.Items.Should().HaveCount(10);
            result.TotalCount.Should().Be(25);
            result.Items.Select(u => u.LastName).Should().Equal(Enumerable.Range(10, 10).Select(i => $"Apellido{i:00}"));
        }

        [Theory]
        [InlineData("ana")]
        [InlineData("PÉREZ")]
        [InlineData("juan@x")]
        public async Task GetByTenantAndRolePagedAsync_Search_MatchesNameLastNameOrEmail(string search)
        {
            using var context = InMemoryDbContextFactory.Create();
            var tenantId = Guid.NewGuid();
            await SeedAsync(context,
                CreateUser("ana@x.com", "Ana", "Pérez", UserRole.Recruiter, tenantId),
                CreateUser("juan@x.com", "Juan", "Gómez", UserRole.Recruiter, tenantId));
            var repository = new UserRepository(context);

            var result = await repository.GetByTenantAndRolePagedAsync(tenantId, UserRole.Recruiter, search, false, 1, 10);

            result.Items.Should().ContainSingle();
            result.TotalCount.Should().Be(1);
        }

        [Fact]
        public async Task GetByTenantAndRolePagedAsync_OtherTenant_DoesNotReturnDataFromFirstTenant()
        {
            using var context = InMemoryDbContextFactory.Create();
            var (_, tenantB) = await SeedTenantUsersAsync(context);
            var repository = new UserRepository(context);

            var result = await repository.GetByTenantAndRolePagedAsync(tenantB, UserRole.Recruiter, null, true, 1, 10);

            result.Items.Should().ContainSingle();
            result.Items[0].Email.Should().Be("b1@x.com");
            result.TotalCount.Should().Be(1);
        }

        [Fact]
        public async Task GetByTenantAndRolePagedAsync_DuplicateNames_UsesIdAsTiebreaker()
        {
            using var context = InMemoryDbContextFactory.Create();
            var tenantId = Guid.NewGuid();
            await SeedAsync(context,
                CreateUser("uno@x.com", "Ana", "Pérez", UserRole.Recruiter, tenantId),
                CreateUser("dos@x.com", "Ana", "Pérez", UserRole.Recruiter, tenantId),
                CreateUser("tres@x.com", "Ana", "Pérez", UserRole.Recruiter, tenantId));
            var repository = new UserRepository(context);

            var first = await repository.GetByTenantAndRolePagedAsync(tenantId, UserRole.Recruiter, null, false, 1, 10);
            var second = await repository.GetByTenantAndRolePagedAsync(tenantId, UserRole.Recruiter, null, false, 1, 10);

            first.Items.Should().HaveCount(3);
            first.Items.Select(u => u.Id).Should().Equal(second.Items.Select(u => u.Id));
            first.Items.Select(u => u.Id).Should().BeInAscendingOrder();
        }
    }
}
