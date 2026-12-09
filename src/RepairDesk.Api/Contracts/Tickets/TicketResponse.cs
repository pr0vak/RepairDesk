namespace RepairDesk.Api.Contracts.Tickets;

public class TicketResponse
{
    public int Id { get; init; }
    public required string DeviceModel { get; init; }
    public required string Problem { get; init; }
    public required string Status { get; init; }
    public string? MasterName { get; init; }
    public string? Result { get; init; }
    public DateTime CreatedAt { get; init; }
    public required IReadOnlyList<TicketHistoryEntryResponse> History { get; init; }
}
