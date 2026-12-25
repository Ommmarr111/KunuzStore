using System.Globalization;
using System.Text;
using Kunuz.Application.Orders;

namespace Kunuz.Infrastructure.Notifications;

public static class OrderMessage
{
    private const int MaxLength = 4000;   // Telegram's limit is 4096

    /// <summary>The essentials come first, so a very long order only ever loses the end of its item list.</summary>
    public static string Format(OrderDto order)
    {
        var text = new StringBuilder()
            .Append("🛒 طلب جديد ").Append(order.Id).Append('\n')
            .Append("الإجمالي: ").Append(Money(order.Total)).Append('\n')
            .Append("العميل: ").Append(order.Customer.Name).Append('\n')
            .Append("الهاتف: ").Append(order.Customer.Phone).Append('\n')
            .Append("العنوان: ").Append(order.Customer.Governorate).Append(" — ").Append(order.Customer.Address).Append('\n');
        if (order.Customer.Notes is { } notes) text.Append("ملاحظات: ").Append(notes).Append('\n');

        text.Append("\nالمنتجات:");
        foreach (var item in order.Items)
        {
            text.Append("\n• ").Append(item.Name);
            if (item.VariantChoice is { } choice) text.Append(" (").Append(choice).Append(')');
            text.Append(" × ").Append(item.Qty).Append(" = ").Append(Money(item.Price * item.Qty));
        }

        if (text.Length <= MaxLength) return text.ToString();
        text.Length = char.IsHighSurrogate(text[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
        return text.Append('…').ToString();
    }

    private static string Money(decimal value) => value.ToString("#,0.##", CultureInfo.InvariantCulture) + " ج.م";
}
