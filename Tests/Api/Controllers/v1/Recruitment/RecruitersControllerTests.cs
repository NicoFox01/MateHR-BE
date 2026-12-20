using FluentAssertions;
using MateHR.Api.Tests.Common;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace MateHR.Tests.Api.Controllers.v1.Recruitment
{
    public class RecruitersControllerTests : IDisposable
    {
        private const string RecruitersPath = "/api/v1/recruitment/recruiters";
        private const string LoginPath = "/api/v1/auth/login";

        private readonly CustomWebApplicationFactory _factory = new();
        public void Dispose() => _factory.Dispose();
        //Test de auth + roles
        [Fact]
        public async Task GetAll_WithoutToken_Returns401()
        {
            var client = _factory.CreateClientWithoutCookies();
            var response = await client.GetAsync(RecruitersPath);
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        }
        [Fact]
        public async Task GetAll_WithEmployeeToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Employee, tenant.Id);

            var response = await client.GetAsync(RecruitersPath);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        [Fact]
        public async Task GetAll_WithRecruiterToken_Returns200()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Recruiter, tenant.Id);

            var response = await client.GetAsync(RecruitersPath);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        [Fact]
        public async Task GetAll_WithAdminToken_Returns200()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.GetAsync(RecruitersPath);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        [Fact]
        public async Task GetAll_WithSuperAdminToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.SuperAdmin, tenant.Id);

            var response = await client.GetAsync(RecruitersPath);

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        //Crear recruiter
        [Fact]
        public async Task Create_WithRecruiterToken_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Recruiter, tenant.Id);

            var response = await client.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana.perez@mail.com",
                password = "secreta123"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        [Fact]
        public async Task Create_WithAdminToken_Returns201WithLocation()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana.perez@mail.com",
                password = "secreta123"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var id = body.GetProperty("id").GetGuid();

            response.Headers.Location.Should().NotBeNull();
            response.Headers.Location!.ToString().Should()
                .Contain($"/api/v1/recruitment/recruiters/{id}");

            body.GetProperty("firstName").GetString().Should().Be("Ana");
            body.GetProperty("lastName").GetString().Should().Be("Pérez");
            body.GetProperty("email").GetString().Should().Be("ana.perez@mail.com");
            body.GetProperty("role").GetString().Should().Be("Recruiter");
            body.GetProperty("tenantId").GetGuid().Should().Be(tenant.Id);
            body.GetProperty("isActive").GetBoolean().Should().BeTrue();
            body.TryGetProperty("passwordHash", out _).Should().BeFalse();
            body.TryGetProperty("securityStamp", out _).Should().BeFalse();
        }
        [Fact]
        public async Task Create_BodyWithRoleAndTenantId_IgnoresThemAndCreatesRecruiter()
        {
            var tenant = _factory.SeedTenant();
            var otherTenantId = Guid.NewGuid();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana.perez@mail.com",
                password = "secreta123",
                role = "Admin",
                tenantId = otherTenantId
            });

            response.StatusCode.Should().Be(HttpStatusCode.Created);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("role").GetString().Should().Be("Recruiter");
            body.GetProperty("tenantId").GetGuid().Should().Be(tenant.Id);
            body.GetProperty("tenantId").GetGuid().Should().NotBe(otherTenantId);
        }
        [Fact]
        public async Task Create_DuplicateEmail_Returns409()
        {
            var tenant = _factory.SeedTenant();
            var otherTenant = _factory.SeedTenant(name: "Otra Empresa", slug: "otra-empresa");
            _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, otherTenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ANA.PEREZ@MAIL.COM",
                password = "secreta123"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        }
        [Fact]
        public async Task Create_InvalidBody_Returns400WithErrors()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var response = await client.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "",
                lastName = "Pérez",
                email = "sin-arroba",
                password = "123"
            });

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            body.TryGetProperty("errors", out var errors).Should().BeTrue();
            errors.ValueKind.Should().Be(JsonValueKind.Object);

            var failedFields = errors.EnumerateObject()
                .Select(p => p.Name.ToLowerInvariant())
                .ToList();
            failedFields.Should().Contain(new[] { "firstname", "email", "password" });
        }
        [Fact]
        public async Task Create_ThenLogin_WithTheNewPassword_Works()
        {
            var tenant = _factory.SeedTenant();
            var adminClient = _factory.CreateClientAs(UserRole.Admin, tenant.Id);

            var created = await adminClient.PostAsJsonAsync(RecruitersPath, new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana.perez@mail.com",
                password = "secreta123"
            });
            created.StatusCode.Should().Be(HttpStatusCode.Created);

            var anonymousClient = _factory.CreateClientWithoutCookies();
            var login = await anonymousClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "ana.perez@mail.com",
                password = "secreta123"
            });

            login.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await login.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
            body.GetProperty("user").GetProperty("email").GetString().Should().Be("ana.perez@mail.com");
        }
        // Listar y ver
        [Fact]
        public async Task GetAll_ReturnsOnlyRecruitersOfMyTenant()
        {
            var myTenant = _factory.SeedTenant();
            var otherTenant = _factory.SeedTenant(name: "Otra Empresa", slug: "otra-empresa");
            _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id);
            _factory.SeedUser("luis.gomez@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id);
            _factory.SeedUser("maria.lopez@mail.com", "secreta123", UserRole.Admin, myTenant.Id);
            _factory.SeedUser("pedro.ruiz@mail.com", "secreta123", UserRole.Recruiter, otherTenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);

            var response = await client.GetAsync(RecruitersPath);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var emails = body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("email").GetString())
                .ToList();

            emails.Should().BeEquivalentTo(new[] { "ana.perez@mail.com", "luis.gomez@mail.com" });
            body.GetProperty("totalCount").GetInt32().Should().Be(2);
        }

        [Fact]
        public async Task GetAll_WithPaging_ReturnsRequestedPage()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            for (var i = 1; i <= 25; i++)
            {
                _factory.SeedUser($"recruiter{i:00}@mail.com", "secreta123", UserRole.Recruiter,
                    myTenant.Id, "Nombre", $"Apellido{i:00}");
            }

            var response = await client.GetAsync($"{RecruitersPath}?pageNumber=2&pageSize=10");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("items").GetArrayLength().Should().Be(10);
            body.GetProperty("totalCount").GetInt32().Should().Be(25);
            body.GetProperty("pageNumber").GetInt32().Should().Be(2);
            body.GetProperty("pageSize").GetInt32().Should().Be(10);

            var items = body.GetProperty("items").EnumerateArray().ToList();
            items[0].GetProperty("lastName").GetString().Should().Be("Apellido11");
            items[9].GetProperty("lastName").GetString().Should().Be("Apellido20");
        }

        [Fact]
        public async Task GetAll_AsRecruiter_IncludeInactiveFlagIsIgnored()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Recruiter, myTenant.Id);
            _factory.SeedUser("ng@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id,
                "nicolas", "gonzalez", isActive: false);
            _factory.SeedUser("np@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id,
                "noelia", "perales");

            var response = await client.GetAsync($"{RecruitersPath}?includeInactive=true");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            var emails = body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("email").GetString())
                .ToList();
            emails.Should().Contain("np@mail.com");
            emails.Should().NotContain("ng@mail.com");
        }
        [Fact]
        public async Task GetAll_AsAdmin_IncludeInactiveReturnsInactive()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var inactiveUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez",
                                                 false);
            var activeUser = _factory.SeedUser("np@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "noelia",
                                                 "perales",
                                                 true);
            var response = await client.GetAsync($"{RecruitersPath}?includeInactive=true");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("totalCount").GetInt32().Should().Be(2);
        }

        [Fact]
        public async Task GetById_AsRecruiter_ActiveRecruiter_Returns200()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Recruiter, myTenant.Id);
            var activeUser = _factory.SeedUser("np@mail.com", "secreta123", UserRole.Recruiter,
                myTenant.Id, "noelia", "perales");

            var response = await client.GetAsync($"{RecruitersPath}/{activeUser.Id}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("id").GetGuid().Should().Be(activeUser.Id);
            body.GetProperty("email").GetString().Should().Be("np@mail.com");
        }

        [Fact]
        public async Task GetById_AsRecruiter_InactiveRecruiter_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Recruiter, myTenant.Id);
            var inactiveUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez",
                                                 false);
            inactiveUser.Deactivate(DateTimeOffset.UtcNow);

            var response = await client.GetAsync($"{RecruitersPath}/{inactiveUser.Id}");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task GetById_AsAdmin_InactiveRecruiter_Returns200()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var inactiveUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez",
                                                 false);
            var response = await client.GetAsync($"{RecruitersPath}/{inactiveUser.Id}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task GetById_UnknownId_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var randomUserId = Guid.NewGuid();
            var response = await client.GetAsync($"{RecruitersPath}/{randomUserId}");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task GetById_RecruiterOfOtherTenant_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var otherTenant = _factory.SeedTenant(name: "Otra Empresa", slug: "otra-empresa");
            var otherTenantRecruiter = _factory.SeedUser("other@mail.com",
                                                          "secreta123",
                                                          UserRole.Recruiter,
                                                          otherTenant.Id,
                                                          "juan",
                                                          "perez");
            var response = await client.GetAsync($"{RecruitersPath}/{otherTenantRecruiter.Id}");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task GetById_UserWithAdminRole_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Admin,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var response = await client.GetAsync($"{RecruitersPath}/{activeUser.Id}");
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Editar
        [Fact]
        public async Task Update_RecruiterEditsOwnData_Returns200()
        {
            var myTenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ng@mail.com", "secreta123", UserRole.Recruiter,
                myTenant.Id, "nicolas", "gonzalez");
            var client = _factory.CreateAuthenticatedClient(recruiter);

            var response = await client.PutAsJsonAsync($"{RecruitersPath}/{recruiter.Id}", new
            {
                firstName = "Nico",
                lastName = "Goncalvez",
                email = recruiter.Email
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("firstName").GetString().Should().Be("Nico");
            body.GetProperty("lastName").GetString().Should().Be("Goncalvez");
            body.GetProperty("email").GetString().Should().Be("ng@mail.com");
        }

        [Fact]
        public async Task Update_RecruiterEditsAnotherRecruiter_Returns403()
        {
            var myTenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var client = _factory.CreateAuthenticatedClient(activeUser);
            var newFirstName = "Nico";
            var newLastName = "Goncalvez";
            var otherRecruiter = _factory.SeedUser("other@mail.com",
                                                    "secreta123",
                                                    UserRole.Recruiter,
                                                    myTenant.Id,
                                                    "other",
                                                    "user");
            var respose = await client.PutAsJsonAsync($"{RecruitersPath}/{otherRecruiter.Id}", new
            {
                firstName = newFirstName,
                lastName = newLastName,
                email = otherRecruiter.Email
            });
            respose.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Update_AdminEditsAnyRecruiterOfTenant_Returns200()
        {
            var myTenant = _factory.SeedTenant();
            var adminClient = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var recruiter = _factory.SeedUser("recruiter@mail.com", "secreta123", UserRole.Recruiter,
                myTenant.Id, "recruiter", "user");

            var response = await adminClient.PutAsJsonAsync($"{RecruitersPath}/{recruiter.Id}", new
            {
                firstName = "Nico",
                lastName = "Goncalvez",
                email = recruiter.Email
            });

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("firstName").GetString().Should().Be("Nico");
        }

        [Fact]
        public async Task Update_UnknownId_AsAdmin_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Admin,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var client = _factory.CreateAuthenticatedClient(activeUser);
            var recruiterUser = _factory.SeedUser("recruiter@mail.com",
                                                    "secreta123",
                                                    UserRole.Recruiter,
                                                    myTenant.Id,
                                                    "recruiter",
                                                    "user");
            var newFirstName = "Nico";
            var newLastName = "Goncalvez";
            var randomId = Guid.NewGuid();
            var respose = await client.PutAsJsonAsync($"{RecruitersPath}/{randomId}", new
            {
                firstName = newFirstName,
                lastName = newLastName,
                email = activeUser.Email
            });
            respose.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Update_RecruiterOfOtherTenant_AsAdmin_Returns404()
        {
            var myTenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Admin,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var client = _factory.CreateAuthenticatedClient(activeUser);
            var otherTenant = _factory.SeedTenant(name: "Otra Empresa", slug: "otra-empresa");
            var otherTenantRecruiter = _factory.SeedUser("other-recruiter@mail.com",
                                                           "secreta123",
                                                           UserRole.Recruiter,
                                                           otherTenant.Id,
                                                           "Other",
                                                           "Recruiter");
            var respose = await client.PutAsJsonAsync($"{RecruitersPath}/{otherTenantRecruiter.Id}", new
            {
                firstName = "NewFirstName",
                lastName = "NewLastName",
                email = otherTenantRecruiter.Email
            });
            respose.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Update_EmailOfAnotherUser_Returns409()
        {
            var myTenant = _factory.SeedTenant();
            var adminClient = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);
            var target = _factory.SeedUser("ng@mail.com", "secreta123", UserRole.Recruiter,
                myTenant.Id, "nicolas", "gonzalez");
            _factory.SeedUser("jp@mail.com", "secreta123", UserRole.Recruiter,
                myTenant.Id, "Juan", "Perez");

            var response = await adminClient.PutAsJsonAsync($"{RecruitersPath}/{target.Id}", new
            {
                firstName = "nicolas",
                lastName = "gonzalez",
                email = "JP@MAIL.COM"
            });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        [Fact]
        public async Task Update_SameEmailAsSelf_Returns200()
        {
            var myTenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Recruiter,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var adminUser = _factory.SeedUser("admin@mail.com", "secreta123", UserRole.Admin, myTenant.Id, "Admin", "User");
            var client = _factory.CreateAuthenticatedClient(adminUser);
            var newEmail = "NG@MAIL.COM";
            var respose = await client.PutAsJsonAsync($"{RecruitersPath}/{activeUser.Id}", new
            {
                firstName = "nicolas",
                lastName = "gonzalez",
                email = newEmail
            });
            respose.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await respose.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("email").GetString().Should().Be("ng@mail.com");
        }

        [Fact]
        public async Task Update_InvalidBody_Returns400()
        {
            var myTenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ng@mail.com",
                                                 "secreta123",
                                                 UserRole.Admin,
                                                 myTenant.Id,
                                                 "nicolas",
                                                 "gonzalez");
            var client = _factory.CreateAuthenticatedClient(activeUser);
            var response = await client.PutAsJsonAsync($"{RecruitersPath}/{activeUser.Id}", new
            {
                firstName = "",
                lastName = "gonzalez",
                email = "ng@mail.com"
            });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Update_WithoutPassword_KeepsOldPassword()
        {
            var myTenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id);
            var adminClient = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);

            var update = await adminClient.PutAsJsonAsync($"{RecruitersPath}/{recruiter.Id}", new
            {
                firstName = "Ana María",
                lastName = "Pérez",
                email = "ana.perez@mail.com"
            });

            update.StatusCode.Should().Be(HttpStatusCode.OK);

            var anonymousClient = _factory.CreateClientWithoutCookies();
            var login = await anonymousClient.PostAsJsonAsync(LoginPath, new
            {
                email = "ana.perez@mail.com",
                password = "secreta123"
            });

            login.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Update_WithNewPassword_ChangesPassword()
        {
            var myTenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, myTenant.Id);
            var adminClient = _factory.CreateClientAs(UserRole.Admin, myTenant.Id);

            var update = await adminClient.PutAsJsonAsync($"{RecruitersPath}/{recruiter.Id}", new
            {
                firstName = "Ana",
                lastName = "Pérez",
                email = "ana.perez@mail.com",
                password = "nuevaClave456"
            });

            update.StatusCode.Should().Be(HttpStatusCode.OK);

            var anonymousClient = _factory.CreateClientWithoutCookies();

            var oldLogin = await anonymousClient.PostAsJsonAsync(LoginPath, new
            {
                email = "ana.perez@mail.com",
                password = "secreta123"
            });
            oldLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            var newLogin = await anonymousClient.PostAsJsonAsync(LoginPath, new
            {
                email = "ana.perez@mail.com",
                password = "nuevaClave456"
            });
            newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Activar y desactivar
        [Fact]
        public async Task Deactivate_AsRecruiter_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateAuthenticatedClient(recruiter);
            var response = await client.PatchAsync($"{RecruitersPath}/{recruiter.Id}/deactivate", null);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Activate_AsRecruiter_Returns403()
        {
            var tenant = _factory.SeedTenant();
            var recruiter = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateAuthenticatedClient(recruiter);
            var response = await client.PatchAsync($"{RecruitersPath}/{recruiter.Id}/activate", null);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Deactivate_AsAdmin_Returns200AndInactive()
        {
            var tenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var response = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/deactivate", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Deactivate_Twice_StaysOk()
        {
            var tenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var response = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/deactivate", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeFalse();
            var newResponse = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/deactivate", null);
            newResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var newBody = await newResponse.Content.ReadFromJsonAsync<JsonElement>();
            newBody.GetProperty("isActive").GetBoolean().Should().BeFalse();
        }

        [Fact]
        public async Task Activate_AsAdmin_Returns200AndActive()
        {
            var tenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id, isActive: false);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var response = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/activate", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task Activate_Twice_StaysOk()
        {
            var tenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id, isActive: false);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var response = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/activate", null);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            body.GetProperty("isActive").GetBoolean().Should().BeTrue();
            var newResponse = await client.PatchAsync($"{RecruitersPath}/{activeUser.Id}/activate", null);
            newResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var newBody = await newResponse.Content.ReadFromJsonAsync<JsonElement>();
            newBody.GetProperty("isActive").GetBoolean().Should().BeTrue();
        }

        [Fact]
        public async Task ActivateOrDeactivate_UnknownId_Returns404()
        {
            var tenant = _factory.SeedTenant();
            var activeUser = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var UnknownId = Guid.NewGuid();
            var response = await client.PatchAsync($"{RecruitersPath}/{UnknownId}/activate", null);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            var newResponse = await client.PatchAsync($"{RecruitersPath}/{UnknownId}/deactivate", null);
            newResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task ActivateOrDeactivate_OtherTenantRecruiter_Returns404()
        {
            var tenant = _factory.SeedTenant();
            var client = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var otherTenant = _factory.SeedTenant(name: "Otra Empresa", slug: "otra-empresa");
            var otherTenantRecruiter = _factory.SeedUser("other.recruiter@mail.com", "secreta123", UserRole.Recruiter, otherTenant.Id);
            var response = await client.PatchAsync($"{RecruitersPath}/{otherTenantRecruiter.Id}/activate", null);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            var newResponse = await client.PatchAsync($"{RecruitersPath}/{otherTenantRecruiter.Id}/deactivate", null);
            newResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Deactivate_ThenLogin_Returns401()
        {
            var tenant = _factory.SeedTenant();
            var adminClient = _factory.CreateClientAs(UserRole.Admin, tenant.Id);
            var recruiter = _factory.SeedUser("ana.perez@mail.com", "secreta123", UserRole.Recruiter, tenant.Id);

            var deactivate = await adminClient.PatchAsync($"{RecruitersPath}/{recruiter.Id}/deactivate", null);
            deactivate.StatusCode.Should().Be(HttpStatusCode.OK);

            var anonymousClient = _factory.CreateClientWithoutCookies();
            var login = await anonymousClient.PostAsJsonAsync(LoginPath, new
            {
                email = "ana.perez@mail.com",
                password = "secreta123"
            });

            login.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

    }
}
