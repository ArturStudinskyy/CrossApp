using Api.Contracts;
using FluentValidation;

namespace Api.Validation;

internal sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(product => product.Sku)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Артикул обов'язковий.")
            .MaximumLength(50).WithMessage("Артикул має містити до 50 символів.");

        RuleFor(product => product.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Назва обов'язкова.")
            .MaximumLength(200).WithMessage("Назва має містити до 200 символів.");

        RuleFor(product => product.Unit)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Одиниця виміру обов'язкова.")
            .MaximumLength(20).WithMessage("Одиниця виміру має містити до 20 символів.");

        RuleFor(product => product.Quantity)
            .NotNull().WithMessage("Кількість обов'язкова.")
            .GreaterThanOrEqualTo(0).WithMessage("Кількість не може бути від'ємною.");
    }
}
