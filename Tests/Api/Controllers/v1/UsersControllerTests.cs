using FluentAssertions;
using MateHR.Api.Tests.Common;
using MateHR.Domain.Users.Enums;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MateHR.Api.Tests.Controllers.v1
{
    public class UsersControllerTests : IDisposable
    {
        private const string UsersPath = "/api/v1/users";

        private readonly CustomWebApplicationFactory _factory = new();

        public void Dispose() => _factory.Dispose();

        [Fact]
        public async Task Create_WithoutToken_Returns401()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientWithoutCookies();

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana@acme.com",
                password = "secreta123",
                role = "Recruiter",
                tenantId = tenant.Id
            });

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Create_WithAdminToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin);

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana@acme.com",
                password = "secreta123",
                role = "Recruiter",
                tenantId = tenant.Id
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Create_SuperAdminValidUser_Returns201WithUserResponse()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana@acme.com",
                password = "secreta123",
                role = "Recruiter",
                tenantId = tenant.Id
            });

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("email").GetString().Should().Be("ana@acme.com");
            body.GetProperty("role").GetString().Should().Be("Recruiter");
        }

        [Fact]
        public async Task Create_DuplicateEmail_Returns409()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var body = new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "dup@acme.com",
                password = "secreta123",
                role = "Recruiter",
                tenantId = tenant.Id
            };

            var first = await client.PostAsJsonAsync(UsersPath, body);
            first.StatusCode.Should().Be(HttpStatusCode.Created);

            var second = await client.PostAsJsonAsync(UsersPath, body);

            second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task Create_InvalidDto_Returns400WithErrors()
        {
            _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "no-es-un-mail",
                password = "123",
                role = "Recruiter",
                tenantId = Guid.NewGuid()
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("errors").ValueKind.Should().Be(JsonValueKind.Object);
        }

        [Fact]
        public async Task Create_SuperAdminWithTenantId_Returns400()
        {
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Root",
                lastName = "Admin",
                email = "root@acme.com",
                password = "secreta123",
                role = "SuperAdmin",
                tenantId = Guid.NewGuid()
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("errors").ValueKind.Should().Be(JsonValueKind.Object);
        }

        [Fact]
        public async Task GetAll_WithoutToken_Returns401()
        {
            var client = _factory.CreateClientWithoutCookies();

            var response = await client.GetAsync(UsersPath);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task GetAll_WithAdminToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.GetAsync($"{UsersPath}?tenantId={tenant.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task GetAll_FilteredByTenantAndRole_ReturnsOnlyMatchingUsers()
        {
            var tenant = _factory.SeedTenant();
            _factory.SeedUser("admin1@acme.com", "secreta123", UserRole.Admin, tenant.Id);
            _factory.SeedUser("admin2@acme.com", "secreta123", UserRole.Admin, tenant.Id);
            _factory.SeedUser("recruiter@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var otherTenant = _factory.SeedTenant("Other", "other");

            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.GetAsync(
                $"{UsersPath}?tenantId={tenant.Id}&role=Admin");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetArrayLength().Should().Be(2);
            body[0].GetProperty("role").GetString().Should().Be("Admin");
        }

        [Fact]
        public async Task ChangeStatus_Deactivate_Returns200WithIsActiveFalse()
        {
            var tenant = _factory.SeedTenant();
            var admin = _factory.SeedUser("admin@acme.com", "secreta123", UserRole.Admin, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PatchAsJsonAsync(
                $"{UsersPath}/{admin.Id}/status",
                new { isActive = false });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task ChangeStatus_Reactivate_Returns200WithIsActiveTrue()
        {
            var tenant = _factory.SeedTenant();
            var admin = _factory.SeedUser("admin@acme.com", "secreta123", UserRole.Admin, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            await client.PatchAsJsonAsync($"{UsersPath}/{admin.Id}/status", new { isActive = false });

            var response = await client.PatchAsJsonAsync(
                $"{UsersPath}/{admin.Id}/status",
                new { isActive = true });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task ChangeStatus_UnknownUser_Returns404()
        {
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PatchAsJsonAsync(
                $"{UsersPath}/{Guid.NewGuid()}/status",
                new { isActive = false });

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        [Fact]
        public async Task GetAll_ByRoleAdmin_ReturnsAdmins()
        {
            var tenantA = _factory.SeedTenant();
            var tenantB = _factory.SeedTenant("Other", "other");
            _factory.SeedUser("admin.a@acme.com", "secreta123", UserRole.Admin, tenantA.Id);
            _factory.SeedUser("admin.b@acme.com", "secreta123", UserRole.Admin, tenantB.Id);
            _factory.SeedUser("recruiter@acme.com", "secreta123", UserRole.Recruiter, tenantA.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.GetAsync($"{UsersPath}?role=Admin");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetArrayLength().Should().Be(2);
            body.EnumerateArray().Should().OnlyContain(u => u.GetProperty("role").GetString() == "Admin");
        }

        [Fact]
        public async Task GetById_ExistingUser_Returns200()
        {
            var tenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.GetAsync($"{UsersPath}/{recruiter.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("id").GetGuid().Should().Be(recruiter.Id);
            body.GetProperty("email").GetString().Should().Be("ana@acme.com");
            body.GetProperty("role").GetString().Should().Be("Recruiter");
            body.TryGetProperty("passwordHash", out _).Should().BeFalse();
            body.TryGetProperty("securityStamp", out _).Should().BeFalse();
        }

        [Fact]
        public async Task GetById_UnknownId_Returns404()
        {
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.GetAsync($"{UsersPath}/{Guid.NewGuid()}");

            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task ChangeStatus_TargetSuperAdmin_Returns403()
        {
            var otherSuperAdmin = _factory.SeedUser("root2@acme.com", "secreta123", UserRole.SuperAdmin);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PatchAsJsonAsync(
                $"{UsersPath}/{otherSuperAdmin.Id}/status",
                new { isActive = false });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Theory]
        [InlineData(UserRole.Admin)]
        [InlineData(UserRole.Recruiter)]
        public async Task Update_AdminOrRecruiter_Returns200(UserRole role)
        {
            var tenant = _factory.SeedTenant();
            var user = _factory.SeedUser("ana@acme.com", "secreta123", role, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PutAsJsonAsync($"{UsersPath}/{user.Id}", new
            {
                firstName = "Ana María",
                lastName = "Pérez",
                email = "ana@acme.com"
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("firstName").GetString().Should().Be("Ana María");
            body.GetProperty("role").GetString().Should().Be(role.ToString());
        }

        [Fact]
        public async Task Update_DuplicateEmail_Returns409()
        {
            var tenant = _factory.SeedTenant();
            var first = _factory.SeedUser("ana@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            _factory.SeedUser("luis@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PutAsJsonAsync($"{UsersPath}/{first.Id}", new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "LUIS@ACME.COM"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task Update_TargetSuperAdmin_Returns403()
        {
            var otherSuperAdmin = _factory.SeedUser("root2@acme.com", "secreta123", UserRole.SuperAdmin);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PutAsJsonAsync($"{UsersPath}/{otherSuperAdmin.Id}", new
            {
                firstName = "Root",
                lastName = "Dos",
                email = "root2@acme.com"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Update_WithNewPassword_ChangesPasswordAndClosesOldSessions()
        {
            var tenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var update = await client.PutAsJsonAsync($"{UsersPath}/{recruiter.Id}", new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana@acme.com",
                password = "nuevaClave456"
            });
            update.StatusCode.Should().Be(HttpStatusCode.OK);

            var anonymousClient = _factory.CreateClientWithoutCookies();
            var oldLogin = await anonymousClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "ana@acme.com",
                password = "secreta123"
            });
            oldLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            var newLogin = await anonymousClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "ana@acme.com",
                password = "nuevaClave456"
            });
            newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Update_InvalidBody_Returns400()
        {
            var tenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PutAsJsonAsync($"{UsersPath}/{recruiter.Id}", new
            {
                firstName = "",
                lastName = "Pérez",
                email = "ana@acme.com"
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Create_Returns201WithLocationToNewUser()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.SuperAdmin);

            var response = await client.PostAsJsonAsync(UsersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana@acme.com",
                password = "secreta123",
                role = "Recruiter",
                tenantId = tenant.Id
            });

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var id = body.GetProperty("id").GetGuid();
            response.Headers.Location!.ToString().Should().EndWith($"{UsersPath}/{id}");
        }

        [Fact]
        public async Task AnyEndpoint_WithAdminToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var user = _factory.SeedUser("ana@acme.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var body = new { firstName = "Ana", lastName = "Pérez", email = "ana@acme.com" };

            (await client.GetAsync($"{UsersPath}/{user.Id}")).StatusCode
                .Should().Be(HttpStatusCode.Forbidden);
            (await client.PutAsJsonAsync($"{UsersPath}/{user.Id}", body)).StatusCode
                .Should().Be(HttpStatusCode.Forbidden);
            (await client.PatchAsJsonAsync($"{UsersPath}/{user.Id}/status", new { isActive = false })).StatusCode
                .Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task AnyEndpoint_WithoutToken_Returns401()
        {
            var id = Guid.NewGuid();
            var client = _factory.CreateClientWithoutCookies();
            var body = new { firstName = "Ana", lastName = "Pérez", email = "ana@acme.com" };

            (await client.GetAsync($"{UsersPath}/{id}")).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized);
            (await client.PutAsJsonAsync($"{UsersPath}/{id}", body)).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized);
            (await client.PatchAsJsonAsync($"{UsersPath}/{id}/status", new { isActive = false })).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized);
        }
    }
}
