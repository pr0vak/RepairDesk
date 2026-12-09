namespace RepairDesk.Api.Contracts.Tickets;

public class CreateTicketRequest
{
    public string? DeviceModel { get; set; }
    public string? Problem { get; set; }
}
