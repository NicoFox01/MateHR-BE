using FluentValidation;
using MateHR.Application.Users.DTOs;
using MateHR.Domain.Users.Entities;

namespace MateHR.Application.Users.Validators
{
    public class CreateRecruiterDtoValidator:AbstractValidator<CreateRecruiterDto>
    {
        public CreateRecruiterDtoValidator()
        {
            RuleFor(x => x.FirstName)
                .NotEmpty()
                .MaximumLength(User.FirstNameMaxLength);
            RuleFor(x => x.LastName)
                .NotEmpty()
                .MaximumLength(User.LastNameMaxLength);
            RuleFor(x => x.Email)
                .NotEmpty()
                .MaximumLength(User.EmailMaxLength)
                .EmailAddress();
            RuleFor(x => x.Password)
                .NotEmpty()
                .MinimumLength(8)
                .MaximumLength(128);
        }
    }
}
