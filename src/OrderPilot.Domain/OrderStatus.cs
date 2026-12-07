namespace OrderPilot.Domain;

public enum OrderStatus
{
    Created = 0,
    Approved = 1,
    Shipped = 2,
    Delivered = 3,
    Rejected = 4,
    Cancelled = 5,
}
