using FluentAssertions;
using MateHR.Domain.Tenants.Entities;
using MateHR.Domain.Users.Entities;
using MateHR.Domain.Users.Enums;

namespace MateHR.Domain.Tests.Users.Entities
{
    public class UserTests
    {
        private static User CreateUser(
            string firstName = "Ana",
            string lastName = "Pérez",
            string email = "ana@acme.com",
            string passwordHash = "hash-123",
            UserRole role = UserRole.Recruiter,
            Guid? tenantId = null)
            => new(firstName, lastName, email, passwordHash, role, tenantId ?? Guid.NewGuid());

        [Fact]
        public void Constructor_ValidUserWithTenant_InitializesUser()
        {
            var tenantId = Guid.NewGuid();

            var user = new User("Ana", "Pérez", "ana@acme.com", "hash-123", UserRole.Recruiter, tenantId);

            user.Id.Should().NotBe(Guid.Empty);
            user.Role.Should().Be(UserRole.Recruiter);
            user.TenantId.Should().Be(tenantId);
            user.IsActive.Should().BeTrue();
            user.SecurityStamp.Should().NotBe(Guid.Empty);
            user.CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(2));
        }

        [Fact]
        public void Constructor_SuperAdminWithTenant_ThrowsArgumentException()
        {
            Action act = () => new User("Ana", "Pérez", "ana@acme.com", "hash-123", UserRole.SuperAdmin, Guid.NewGuid());

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("tenantId");
        }

        [Fact]
        public void Constructor_RoleWithoutTenant_ThrowsArgumentException()
        {
            Action act = () => new User("Ana", "Pérez", "ana@acme.com", "hash-123", UserRole.Admin, null);

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("tenantId");
        }

        [Fact]
        public void Constructor_TenantIdEmpty_ThrowsArgumentException()
        {
            Action act = () => new User("Ana", "Pérez", "ana@acme.com", "hash-123", UserRole.Employee, Guid.Empty);

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("tenantId");
        }

        [Fact]
        public void Constructor_UndefinedRole_ThrowsArgumentOutOfRangeException()
        {
            Action act = () => new User("Ana", "Pérez", "ana@acme.com", "hash-123", (UserRole)999, Guid.NewGuid());

            act.Should().Throw<ArgumentOutOfRangeException>();
        }

        [Fact]
        public void Constructor_MixedCaseEmail_NormalizesToLowercase()
        {
            var user = new User("Ana", "Pérez", "  ANA.PEREZ@ACME.COM  ", "hash-123", UserRole.Recruiter, Guid.NewGuid());

            user.Email.Should().Be("ana.perez@acme.com");
        }

        [Fact]
        public void Constructor_WhitespaceFirstName_ThrowsArgumentException()
        {
            Action act = () => CreateUser(firstName: "  ");

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("firstName");
        }

        [Fact]
        public void Constructor_WhitespaceLastName_ThrowsArgumentException()
        {
            Action act = () => CreateUser(lastName: "  ");

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("lastName");
        }

        [Fact]
        public void Constructor_WhitespacePasswordHash_ThrowsArgumentException()
        {
            Action act = () => CreateUser(passwordHash: "");

            act.Should().Throw<ArgumentException>().Which.ParamName.Should().Be("passwordHash");
        }

        [Fact]
        public void RecordLogin_ValidMoment_UpdatesLastLoginAt()
        {
            var user = CreateUser();
            var moment = DateTimeOffset.UtcNow.AddMinutes(1);

            user.RecordLogin(moment);

            user.LastLoginAt.Should().Be(moment);
            user.UpdatedAt.Should().Be(moment);
        }

        [Fact]
        public void RecordLogin_MomentBeforeCreatedAt_ThrowsArgumentOutOfRangeException()
        {
            var user = CreateUser();
            var moment = user.CreatedAt.AddSeconds(-1);

            Action act = () => user.RecordLogin(moment);

            act.Should().Throw<ArgumentOutOfRangeException>();
            user.LastLoginAt.Should().BeNull();
        }

        [Fact]
        public void ChangePassword_NewHash_UpdatesHashAndRegeneratesSecurityStamp()
        {
            var user = CreateUser();
            var originalStamp = user.SecurityStamp;

            user.ChangePassword("hash-nuevo");

            user.PasswordHash.Should().Be("hash-nuevo");
            user.SecurityStamp.Should().NotBe(originalStamp);
            user.UpdatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(2));
        }

        [Fact]
        public void ChangePassword_WhitespaceHash_ThrowsArgumentException()
        {
            var user = CreateUser();
            var originalHash = user.PasswordHash;
            var originalStamp = user.SecurityStamp;

            Action act = () => user.ChangePassword("   ");

            act.Should().Throw<ArgumentException>();
            user.PasswordHash.Should().Be(originalHash);
            user.SecurityStamp.Should().Be(originalStamp);
        }

        [Fact]
        public void Deactivate_ActiveUser_DeactivatesAndRegeneratesStamp()
        {
            var user = CreateUser();
            var originalStamp = user.SecurityStamp;
            var moment = DateTimeOffset.UtcNow;

            user.Deactivate(moment);

            user.IsActive.Should().BeFalse();
            user.SecurityStamp.Should().NotBe(originalStamp);
            user.UpdatedAt.Should().Be(moment);
        }

        [Fact]
        public void Deactivate_AlreadyInactive_ThrowsInvalidOperationException()
        {
            var user = CreateUser();
            user.Deactivate(DateTimeOffset.UtcNow);

            Action act = () => user.Deactivate(DateTimeOffset.UtcNow);

            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void Activate_InactiveUser_ActivatesAndRegeneratesStamp()
        {
            var user = CreateUser();
            user.Deactivate(DateTimeOffset.UtcNow);
            var stampAfterDeactivate = user.SecurityStamp;
            var moment = DateTimeOffset.UtcNow;

            user.Activate(moment);

            user.IsActive.Should().BeTrue();
            user.SecurityStamp.Should().NotBe(stampAfterDeactivate);
            user.UpdatedAt.Should().Be(moment);
        }

        [Fact]
        public void Activate_AlreadyActive_ThrowsInvalidOperationException()
        {
            var user = CreateUser();

            Action act = () => user.Activate(DateTimeOffset.UtcNow);

            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void CanAuthenticate_ActiveUser_ReturnsTrue()
        {
            var user = CreateUser();

            user.CanAuthenticate().Should().BeTrue();
        }

        [Fact]
        public void CanAuthenticate_InactiveUser_ReturnsFalse()
        {
            var user = CreateUser();
            user.Deactivate(DateTimeOffset.UtcNow);

            user.CanAuthenticate().Should().BeFalse();
        }

        [Fact]
        public void UpdateProfile_WithValidData_UpdatesProfileAndPreservesUnchangedProperties()
        {
            var tenantId = Guid.NewGuid();
            var user = new User("Juan", "Gomez", "juan@mail.com", "hash-123", UserRole.Recruiter, tenantId);
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousId = user.Id;
            var previousTenantId = user.TenantId;
            var previousRole = user.Role;
            var previousCreatedAt = user.CreatedAt;
            var passwordHash = user.PasswordHash;
            var previousLastLoginAt = user.LastLoginAt;
            var previousIsActive = user.IsActive;

            Action act = () => user.UpdateProfile("Ana", "Pérez", "ana@mail.com");
            act.Should().NotThrow();

            user.Email.Should().Be("ana@mail.com");
            user.FirstName.Should().Be("Ana");
            user.LastName.Should().Be("Pérez");
            user.SecurityStamp.Should().NotBe(previousStamp);
            user.UpdatedAt.Should().BeAfter(previousUpdatedAt);
            user.UpdatedAt.Offset.Should().Be(TimeSpan.Zero);
            user.Id.Should().Be(previousId);
            user.TenantId.Should().Be(previousTenantId);
            user.Role.Should().Be(previousRole);
            user.CreatedAt.Should().Be(previousCreatedAt);
            user.PasswordHash.Should().Be(passwordHash);
            user.LastLoginAt.Should().Be(previousLastLoginAt);
            user.IsActive.Should().Be(previousIsActive);
        }

        [Fact]
        public void UpdateProfile_WithDifferentEmail_UpdatesEmailAndChangesSecurityStamp()
        {
            var tenantId = Guid.NewGuid();
            var user = new User("Juan", "Gomez", "juan@mail.com", "hash-123", UserRole.Recruiter, tenantId);
            var previousStamp = user.SecurityStamp;

            Action act = () => user.UpdateProfile(user.FirstName, user.LastName, "nuevo@mail.com");
            act.Should().NotThrow();
            user.SecurityStamp.Should().NotBe(previousStamp);
            user.Email.Should().Be("nuevo@mail.com");
        }

        [Fact]
        public void UpdateProfile_WithSameNormalizedEmail_UpdatesProfileWithoutChangingSecurityStamp()
        {
            var tenantId = Guid.NewGuid();
            var user = new User("Juan", "Gomez", "juan@mail.com", "hash-123", UserRole.Recruiter, tenantId);
            var previousStamp = user.SecurityStamp;

            Action act = () => user.UpdateProfile(user.FirstName, user.LastName, "JUan@mail.com");
            act.Should().NotThrow();
            user.SecurityStamp.Should().Be(previousStamp);
            user.Email.Should().Be("juan@mail.com");
        }


        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void UpdateProfile_WithInvalidFirstName_ThrowsArgumentExceptionAndPreservesState(
            string firstName)
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;

            Action act = () => user.UpdateProfile(firstName, "Pérez", "ana@mail.com");

            act.Should().Throw<ArgumentException>().WithParameterName("firstName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        [Fact]
        public void UpdateProfile_WithTooLongFirstName_ThrowsArgumentExceptionAndPreservesState()
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            var tooLongFirstName = new string('A', User.FirstNameMaxLength + 1);

            Action act = () => user.UpdateProfile(tooLongFirstName, "Pérez", "ana@mail.com");

            act.Should().Throw<ArgumentException>().WithParameterName("firstName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void UpdateProfile_WithInvalidLastName_ThrowsArgumentExceptionAndPreservesState(
            string lastName)
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;

            Action act = () => user.UpdateProfile("Ana", lastName, "ana@mail.com");

            act.Should().Throw<ArgumentException>().WithParameterName("lastName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        [Fact]
        public void UpdateProfile_WithTooLongLastName_ThrowsArgumentExceptionAndPreservesState()
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            var tooLongLastName = new string('A', User.LastNameMaxLength + 1);

            Action act = () => user.UpdateProfile("Ana", tooLongLastName, "ana@mail.com");

            act.Should().Throw<ArgumentException>().WithParameterName("lastName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("invalid-email")]
        public void UpdateProfile_WithInvalidEmail_ThrowsArgumentExceptionAndPreservesState(
            string email)
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;

            Action act = () => user.UpdateProfile("Ana", "Pérez", email);

            act.Should().Throw<ArgumentException>().WithParameterName("email");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        [Fact]
        public void UpdateProfile_WithTooLongEmail_ThrowsArgumentExceptionAndPreservesState()
        {
            var user = CreateUser();
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            var tooLongEmail = new string('a', User.EmailMaxLength - "@mail.com".Length + 1) + "@mail.com";

            Action act = () => user.UpdateProfile("Ana", "Pérez", tooLongEmail);

            act.Should().Throw<ArgumentException>().WithParameterName("email");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }

        private static void AssertProfileUnchanged(
            User user,
            string firstName,
            string lastName,
            string email,
            Guid securityStamp,
            DateTimeOffset updatedAt,
            string passwordHash)
        {
            user.FirstName.Should().Be(firstName);
            user.LastName.Should().Be(lastName);
            user.Email.Should().Be(email);
            user.SecurityStamp.Should().Be(securityStamp);
            user.UpdatedAt.Should().Be(updatedAt);
            user.PasswordHash.Should().Be(passwordHash);
        }
        [Fact]
        public void UpdateProfile_WithInvalidLastName_DoesNotChangeFirstName()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;

            Action act = () => user.UpdateProfile("María", "", "maria@mail.com");

            act.Should().Throw<ArgumentException>().WithParameterName("lastName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithTooLongLastName_DoesNotChangeFirstName()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            var lastNameTooLong = new string('A', User.LastNameMaxLength + 1);
            Action act = () => user.UpdateProfile("María", lastNameTooLong, "maria@mail.com");
            act.Should().Throw<ArgumentException>().WithParameterName("lastName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithInvalidEmail_DoesNotChangeNames()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            Action act = () => user.UpdateProfile("María", "Pérez", "invalid-email");
            act.Should().Throw<ArgumentException>().WithParameterName("email");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithEmptyEmail_DoesNotChangeNames()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            Action act = () => user.UpdateProfile("María", "Gómez", "   ");
            act.Should().Throw<ArgumentException>().WithParameterName("email");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithTooLongEmail_DoesNotChangeNames()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            var emailTooLong = new string('A', User.EmailMaxLength + 1);
            Action act = () => user.UpdateProfile("María", "Pérez", emailTooLong);
            act.Should().Throw<ArgumentException>().WithParameterName("email");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithInvalidFirstName_DoesNotChangeLastNameNorEmail()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            Action act = () => user.UpdateProfile("   ", "Gómez", "maria@mail.com");
            act.Should().Throw<ArgumentException>().WithParameterName("firstName");
            AssertProfileUnchanged(user, previousFirstName, previousLastName, previousEmail,
                previousStamp, previousUpdatedAt, previousPasswordHash);
        }
        [Fact]
        public void UpdateProfile_WithValidData_TrimsNames()
        {
            var user = CreateUser(firstName: "Juan", lastName: "Gomez", email: "juan@mail.com");
            var previousFirstName = user.FirstName;
            var previousLastName = user.LastName;
            var previousEmail = user.Email;
            var previousStamp = user.SecurityStamp;
            var previousUpdatedAt = user.UpdatedAt;
            var previousPasswordHash = user.PasswordHash;
            user.UpdateProfile(" María ", " Pérez ", "maria@mail.com");
            user.FirstName.Should().Be("María");
            user.LastName.Should().Be("Pérez");
            user.Email.Should().Be("maria@mail.com");
        }
    }
}
