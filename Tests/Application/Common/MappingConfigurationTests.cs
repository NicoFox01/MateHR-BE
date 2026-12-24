using AutoMapper;
using FluentAssertions;
using MateHR.Application.Recruitment.Areas.DTOs;
using MateHR.Application.Recruitment.Areas.Mappings;
using MateHR.Application.Recruitment.JobStatuses.DTOs;
using MateHR.Application.Recruitment.JobStatuses.Mappings;
using MateHR.Application.Tenants.DTOs;
using MateHR.Application.Tenants.Mappings;
using MateHR.Application.Users.DTOs;
using MateHR.Application.Users.Mappings;
using MateHR.Domain.Common;
using MateHR.Domain.Recruitment.Entities;
using MateHR.Domain.Tenants.Entities;
using MateHR.Domain.Tenants.Enums;
using MateHR.Domain.Tenants.ValueObjects;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace MateHR.Application.Tests.Common
{
    public class MappingConfigurationTests
    {
        private static Tenant CreateTenant() => new(
            "Acme Corp",
            "Acme Corp",
            "20304050601",
            "owner@acme.com",
            Industry.Technology,
            null,
            TenantStatus.Active,
            RecruitmentMode.Internal,
            SubscriptionType.Free);

        [Fact]
        public void TenantMapping_AssertConfigurationIsValid_Passes()
        {
            var configuration = new MapperConfiguration(cfg => cfg.AddProfile<TenantMapping>(), NullLoggerFactory.Instance);

            Action act = () => configuration.AssertConfigurationIsValid();

            act.Should().NotThrow<AutoMapperConfigurationException>();
        }

        [Fact]
        public void UserMapping_AssertConfigurationIsValid_Passes()
        {
            var configuration = new MapperConfiguration(cfg => cfg.AddProfile<UserMapping>(), NullLoggerFactory.Instance);

            Action act = () => configuration.AssertConfigurationIsValid();

            act.Should().NotThrow<AutoMapperConfigurationException>();
        }

        [Fact]
        public void Map_PagedResultOfUserToPagedResultOfUserResponse_MapsItems()
        {
            var mapper = TestMapper.Create();
            var tenantId = Guid.NewGuid();
            var items = new List<User>
            {
                new("Ana", "Pérez", "ana@x.com", "hash", UserRole.Recruiter, tenantId)
            };
            var paged = new PagedResult<User>(items, 1, 20, 1);

            var mapped = mapper.Map<PagedResult<UserResponse>>(paged);

            mapped.Items.Should().ContainSingle();
            mapped.Items[0].Email.Should().Be("ana@x.com");
            mapped.Items[0].Role.Should().Be(UserRole.Recruiter);
            mapped.PageNumber.Should().Be(1);
            mapped.PageSize.Should().Be(20);
            mapped.TotalCount.Should().Be(1);
        }

        [Fact]
        public void JobStatusMapping_AssertConfigurationIsValid_Passes()
        {
            var configuration = new MapperConfiguration(cfg => cfg.AddProfile<JobStatusMapping>(), NullLoggerFactory.Instance);

            Action act = () => configuration.AssertConfigurationIsValid();

            act.Should().NotThrow<AutoMapperConfigurationException>();
        }

        [Fact]
        public void AreaMapping_AssertConfigurationIsValid_Passes()
        {
            var configuration = new MapperConfiguration(cfg => cfg.AddProfile<AreaMapping>(), NullLoggerFactory.Instance);

            Action act = () => configuration.AssertConfigurationIsValid();

            act.Should().NotThrow<AutoMapperConfigurationException>();
        }

        [Fact]
        public void Map_AreaToAreaResponse_MapsProperties()
        {
            var mapper = TestMapper.Create();
            var tenantId = Guid.NewGuid();
            var area = new Area(tenantId, "Ventas");

            var response = mapper.Map<AreaResponse>(area);

            response.Id.Should().Be(area.Id);
            response.TenantId.Should().Be(tenantId);
            response.Name.Should().Be("Ventas");
            response.IsActive.Should().BeTrue();
        }

        [Fact]
        public void Map_JobStatusToJobStatusResponse_MapsProperties()
        {
            var mapper = TestMapper.Create();
            var tenantId = Guid.NewGuid();
            var status = new JobStatus(tenantId, "Abierto");

            var response = mapper.Map<JobStatusResponse>(status);

            response.Id.Should().Be(status.Id);
            response.TenantId.Should().Be(tenantId);
            response.Name.Should().Be("Abierto");
        }

        [Fact]
        public void Map_PagedResultOfJobStatusToPagedResultOfJobStatusResponse_MapsItems()
        {
            var mapper = TestMapper.Create();
            var tenantId = Guid.NewGuid();
            var items = new List<JobStatus> { new(tenantId, "Abierto"), new(tenantId, "Cerrado") };
            var paged = new PagedResult<JobStatus>(items, 1, 20, 2);

            var mapped = mapper.Map<PagedResult<JobStatusResponse>>(paged);

            mapped.Items.Should().HaveCount(2);
            mapped.Items.Should().AllBeOfType<JobStatusResponse>();
            mapped.PageNumber.Should().Be(1);
            mapped.PageSize.Should().Be(20);
            mapped.TotalCount.Should().Be(2);
        }
        [Fact]
        public void RecruitmentMappings_AssertConfigurationIsValid_Passes()
        {
            var configuration = new MapperConfiguration(cfg => cfg.AddMaps(typeof(MateHR.Application.DependencyInjection).Assembly),
                NullLoggerFactory.Instance);
            Action act = () => configuration.AssertConfigurationIsValid();
            act.Should().NotThrow<AutoMapperConfigurationException>();
        }

        [Fact]
        public void Map_TenantToTenantResponse_MapsProperties()
        {
            var mapper = TestMapper.Create();
            var tenant = CreateTenant();

            var response = mapper.Map<TenantResponse>(tenant);

            response.Id.Should().Be(tenant.Id);
            response.Name.Should().Be(tenant.Name);
            response.Slug.Should().Be(tenant.Slug);
            response.CUIT.Should().Be(tenant.CUIT);
            response.OwnerEmail.Should().Be(tenant.OwnerEmail);
            response.Industry.Should().Be(tenant.Industry);
            response.Status.Should().Be(tenant.Status);
            response.RecruitmentMode.Should().Be(tenant.RecruitmentMode);
            response.SubscriptionType.Should().Be(tenant.SubscriptionType);
            response.CreatedAt.Should().Be(tenant.CreatedAt);
        }

        [Fact]
        public void Map_AddressDtoToAddress_MapsProperties()
        {
            var mapper = TestMapper.Create();
            var dto = new AddressDto
            {
                Street = "Av. Siempre Viva 742",
                City = "Springfield",
                State = "Buenos Aires",
                Country = "Argentina",
                PostalCode = "1900"
            };

            var address = mapper.Map<Address>(dto);

            address.Street.Should().Be(dto.Street);
            address.City.Should().Be(dto.City);
            address.State.Should().Be(dto.State);
            address.Country.Should().Be(dto.Country);
            address.PostalCode.Should().Be(dto.PostalCode);
        }

        [Fact]
        public void Map_AddressToAddressDto_MapsProperties()
        {
            var mapper = TestMapper.Create();
            var address = new Address
            {
                Street = "Av. Siempre Viva 742",
                City = "Springfield",
                State = "Buenos Aires",
                Country = "Argentina",
                PostalCode = "1900"
            };

            var dto = mapper.Map<AddressDto>(address);

            dto.Street.Should().Be(address.Street);
            dto.City.Should().Be(address.City);
            dto.State.Should().Be(address.State);
            dto.Country.Should().Be(address.Country);
            dto.PostalCode.Should().Be(address.PostalCode);
        }

        [Fact]
        public void Map_PagedResultOfTenantToPagedResultOfTenantResponse_MapsItems()
        {
            var mapper = TestMapper.Create();
            var items = new List<Tenant> { CreateTenant(), CreateTenant() };
            var paged = new PagedResult<Tenant>(items, 1, 20, 2);

            var mapped = mapper.Map<PagedResult<TenantResponse>>(paged);

            mapped.Items.Should().HaveCount(2);
            mapped.Items.Should().AllBeOfType<TenantResponse>();
            mapped.PageNumber.Should().Be(1);
            mapped.PageSize.Should().Be(20);
            mapped.TotalCount.Should().Be(2);
        }
    }
}
