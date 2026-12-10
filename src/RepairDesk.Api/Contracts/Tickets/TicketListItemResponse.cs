namespace RepairDesk.Api.Contracts.Tickets;

public class TicketListItemResponse
{
    public int Id { get; init; }
    public required string DeviceModel { get; init; }
    public required string Problem { get; init; }
    public required string Status { get; init; }
    public DateTime CreatedAt { get; init; }
}
