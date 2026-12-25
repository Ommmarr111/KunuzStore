using System.Text.RegularExpressions;
using Kunuz.Domain.Common;
using Kunuz.Domain.Exceptions;

namespace Kunuz.Domain.Entities;

public partial class Category
{
    public const int NameMaxLength = 60;
    public const int IconMaxLength = 40;
    public const int ColorMaxLength = 7;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = default!;
    public string Icon { get; private set; } = default!;
    public string Color { get; private set; } = default!;
    public Guid? ParentCategoryId { get; private set; }      // null = قسم رئيسي

    private Category() { }   // EF Core

    public static Category Create(string name, string icon, string color, Guid? parentCategoryId = null)
    {
        var category = new Category();
        category.Update(name, icon, color);
        category.SetParent(parentCategoryId);
        return category;
    }

    public void Update(string name, string icon, string color)
    {
        name = Guard.Required(name, NameMaxLength, "name");
        icon = Guard.Required(icon, IconMaxLength, "icon");
        if (color is null || !HexColor().IsMatch(color))
            throw Guard.Invalid("color must be a hex color such as #1E4640.");

        (Name, Icon, Color) = (name, icon, color);
    }

    /// <summary>Null makes this a top-level category. Longer cycles need the whole tree; see CategoryTree.</summary>
    public void SetParent(Guid? parentCategoryId)
    {
        if (parentCategoryId is not null && parentCategoryId == Id)
            throw new DomainException("CATEGORY_CYCLE", "A category cannot be its own parent.");
        ParentCategoryId = parentCategoryId;
    }

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColor();
}
