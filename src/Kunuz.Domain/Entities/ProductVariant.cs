using Kunuz.Domain.Common;

namespace Kunuz.Domain.Entities;

/// <summary>A choice the customer must make, e.g. label "المقاس" with options "صغير" and "كبير".</summary>
public class ProductVariant
{
    public const int LabelMaxLength = 60;
    public const int OptionMaxLength = 100;

    private readonly List<string> _options = [];

    public string Label { get; private set; } = default!;
    public IReadOnlyList<string> Options => _options;

    private ProductVariant() { }   // EF Core

    public static ProductVariant Create(string label, IEnumerable<string> options)
    {
        var variant = new ProductVariant { Label = Guard.Required(label, LabelMaxLength, "variant label") };
        variant._options.AddRange(options.Select(o => Guard.Required(o, OptionMaxLength, "variant option")));

        if (variant._options.Count == 0)
            throw Guard.Invalid("A variant needs at least one option.");
        if (variant._options.Distinct().Count() != variant._options.Count)
            throw Guard.Invalid("Variant options must be unique.");
        return variant;
    }
}
