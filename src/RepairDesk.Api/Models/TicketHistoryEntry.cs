using System.ComponentModel.DataAnnotations.Schema;

namespace RepairDesk.Api.Models;

public class TicketHistoryEntry
{
    public int Id { get; set; }

    public int TicketId { get; set; }
    public required Ticket Ticket { get; set; }

    public Guid ActorId { get; set; }

    public TicketStatus Status { get; set; }
    public DateTime OccurredAt { get; set; }
}
