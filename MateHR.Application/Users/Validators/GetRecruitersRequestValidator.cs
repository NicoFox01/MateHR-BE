using FluentValidation;
using MateHR.Application.Users.DTOs;

namespace MateHR.Application.Users.Validators
{
    public class GetRecruitersRequestValidator : AbstractValidator<GetRecruitersRequest>
    {
        public GetRecruitersRequestValidator()
        {
            RuleFor(x => x.PageNumber)
                .GreaterThan(0)
                .WithMessage("El número de página debe ser mayor a 0.");
            RuleFor(x => x.PageSize)
                .GreaterThan(0)
                .LessThanOrEqualTo(100)
                .WithMessage("El tamaño de página debe estar entre 1 y 100.");
        }
    }
}
