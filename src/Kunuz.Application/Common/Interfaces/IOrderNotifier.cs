using Kunuz.Application.Orders;

namespace Kunuz.Application.Common.Interfaces;

public interface IOrderNotifier
{
    /// <summary>Queues a notification and returns at once. Must never throw: the order is already saved.</summary>
    void OrderCreated(OrderDto order);
}
