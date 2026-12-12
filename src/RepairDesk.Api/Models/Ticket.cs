namespace RepairDesk.Api.Models;

public class Ticket
{
    public int Id { get; set; }
    public Guid ClientId { get; set; }
    public Guid? MasterId { get; set; }
    public required string DeviceModel { get; set; }
    public required string Problem { get; set; }
    public string? Result { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public DateTime CreatedAt { get; set; }
}
