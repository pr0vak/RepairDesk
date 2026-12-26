using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.Contracts.Tickets;

public class GetMyTicketsRequest
{
    [FromQuery(Name = "status")]
    public TicketStatus? Status { get; init; }

    [FromQuery(Name = "page")]
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize")]
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}
