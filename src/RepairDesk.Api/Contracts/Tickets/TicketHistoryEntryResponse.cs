
namespace RepairDesk.Api.Contracts.Tickets;

public class TicketHistoryEntryResponse
{
    public DateTime OccurredAt { get; init; }
    public required string Author { get; init; }
    public required string Status { get; init; }
}
