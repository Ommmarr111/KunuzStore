using FluentValidation;
using Kunuz.Domain.Entities;

namespace Kunuz.Application.Orders;

public sealed class CreateOrderValidator : AbstractValidator<CreateOrderRequest>
{
    public const int MaxLines = 50;
    public const int MaxQty = 99;   // same cap as the frontend's quantity stepper

    public CreateOrderValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Customer).NotNull().WithMessage("customer is required.")
            .ChildRules(customer =>
            {
                customer.RuleFor(c => c!.Name).NotEmpty().MaximumLength(Order.CustomerNameMaxLength).WithName("customer.name");
                customer.RuleFor(c => c!.Phone).Must(p => Order.IsValidPhone(p?.Trim()))
                    .WithMessage("customer.phone must be a valid Egyptian mobile number, e.g. 01012345678.");
                customer.RuleFor(c => c!.Governorate).NotEmpty().MaximumLength(Order.GovernorateMaxLength).WithName("customer.governorate");
                customer.RuleFor(c => c!.Address).NotEmpty().MaximumLength(Order.AddressMaxLength).WithName("customer.address");
                customer.RuleFor(c => c!.Notes).MaximumLength(Order.NotesMaxLength).WithName("customer.notes");
            });

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("items must contain at least one product.")
            .Must(items => items!.Count <= MaxLines).WithMessage($"An order can have at most {MaxLines} lines.");

        RuleForEach(x => x.Items).NotNull().WithMessage("items cannot contain null.")
            .ChildRules(item =>
            {
                item.RuleFor(i => i!.ProductId).Must(id => id is { } value && value != Guid.Empty).WithMessage("productId is required for every item.");
                item.RuleFor(i => i!.Qty).Must(qty => qty is >= 1 and <= MaxQty)
                    .WithMessage($"qty must be between 1 and {MaxQty}.");
            });
    }
}
