using FluentValidation;
using MateHR.Application.Users.DTOs;
using MateHR.Domain.Users.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace MateHR.Application.Users.Validators
{
    public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
    {
        public UpdateUserRequestValidator()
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
                .MinimumLength(8)
                .MaximumLength(128)
                .When(x => !string.IsNullOrWhiteSpace(x.Password));
        }
    }
}
