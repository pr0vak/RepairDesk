using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Contracts.Tickets;
using RepairDesk.Api.Data;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TicketsController(RepairDeskDbContext dbContext) : ControllerBase
    {
        [HttpGet("{id:int}")]
        [Authorize(Roles = $"{nameof(UserRole.Client)},{nameof(UserRole.Master)}")]
        public async Task<ActionResult<TicketResponse>> GetById(int id, CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var userId))
            {
                return Unauthorized();
            }

            var isMaster = User.IsInRole(nameof(UserRole.Master));

            var ticket = await dbContext.Tickets
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == id &&
                    (isMaster ? t.MasterId == userId : t.ClientId == userId),
                    cancellationToken);

            if (ticket is null)
            {
                return NotFound();
            }

            var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

            return Ok(ticketResponse);
        }

        [HttpPost]
        [Authorize(Roles = nameof(UserRole.Client))]
        public async Task<ActionResult<TicketResponse>> Create(
            [FromBody] CreateTicketRequest createTicketRequest, CancellationToken cancellationToken)
        {
            var deviceModel = createTicketRequest.DeviceModel?.Trim() ?? string.Empty;

            if (deviceModel.Length is < 1 or > 120)
            {
                ModelState.AddModelError("deviceModel", "Укажите модель устройства длиной от 1 до 120 символов.");
            }

            var problem = createTicketRequest.Problem?.Trim() ?? string.Empty;

            if (problem.Length is < 1 or > 2000)
            {
                ModelState.AddModelError("problem", "Укажите описание проблемы длиной от 1 до 2000 символов.");
            }

            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var clientId))
            {
                return Unauthorized();
            }

            var authorName = await dbContext.Users
                .Where(user => user.Id == clientId)
                .Select(user => user.FirstName)
                .SingleOrDefaultAsync(cancellationToken);

            if (authorName is null)
            {
                return Unauthorized();
            }

            var now = DateTime.UtcNow;
            var ticket = new Ticket
            {
                ClientId = clientId,
                DeviceModel = deviceModel,
                Problem = problem,
                CreatedAt = now
            };
            var ticketHistoryEntry = new TicketHistoryEntry
            {
                Ticket = ticket,
                ActorId = clientId,
                Status = ticket.Status,
                OccurredAt = now
            };

            dbContext.Tickets.Add(ticket);
            dbContext.TicketHistoryEntries.Add(ticketHistoryEntry);
            await dbContext.SaveChangesAsync(cancellationToken);

            var ticketResponse = new TicketResponse
            {
                Id = ticket.Id,
                DeviceModel = ticket.DeviceModel,
                Problem = ticket.Problem,
                Status = ticket.Status.ToString(),
                CreatedAt = now,
                History = [
                    new()
                    {
                        OccurredAt = now,
                        Author = authorName,
                        Status = ticket.Status.ToString()
                    }
                ]
            };

            return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, ticketResponse);
        }

        [HttpGet("mine")]
        [Authorize(Roles = $"{nameof(UserRole.Client)},{nameof(UserRole.Master)}")]
        public async Task<ActionResult<List<TicketListItemResponse>>> Mine(CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var userId))
            {
                return Unauthorized();
            }

            var isMaster = User.IsInRole(nameof(UserRole.Master));

            var tickets = await dbContext.Tickets
                .AsNoTracking()
                .Where(t => isMaster ? t.MasterId == userId : t.ClientId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Select(t => new TicketListItemResponse
                {
                    Id = t.Id,
                    DeviceModel = t.DeviceModel,
                    Problem = t.Problem,
                    Status = t.Status.ToString(),
                    CreatedAt = t.CreatedAt
                }).ToListAsync(cancellationToken);

            return Ok(tickets);
        }

        [HttpGet("queue")]
        [Authorize(Roles = nameof(UserRole.Master))]
        public async Task<ActionResult<List<TicketListItemResponse>>> GetQueue(CancellationToken cancellationToken)
        {
            var tickets = await dbContext.Tickets
                .AsNoTracking()
                .Where(t => t.Status == TicketStatus.New)
                .OrderBy(t => t.CreatedAt)
                .ThenBy(t => t.Id)
                .Select(t => new TicketListItemResponse
                {
                    Id = t.Id,
                    DeviceModel = t.DeviceModel,
                    Problem = t.Problem,
                    Status = t.Status.ToString(),
                    CreatedAt = t.CreatedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(tickets);
        }

        [HttpPost("{id:int}/claim")]
        [Authorize(Roles = nameof(UserRole.Master))]
        public async Task<ActionResult<TicketResponse>> Claim(int id, CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var masterId))
            {
                return Unauthorized();
            }

            var ticket = await dbContext.Tickets
                .SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

            if (ticket is null)
            {
                return NotFound();
            }

            if (ticket.Status != TicketStatus.New)
            {
                return Conflict(new { message = "Заявка больше недоступна для назначения" });
            }

            ticket.MasterId = masterId;
            ticket.Status = TicketStatus.InProgress;

            var historyEntry = new TicketHistoryEntry
            {
                Ticket = ticket,
                ActorId = masterId,
                Status = ticket.Status,
                OccurredAt = DateTime.UtcNow
            };

            dbContext.TicketHistoryEntries.Add(historyEntry);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "Заявка больше недоступна для назначения" });
            }

            var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

            return Ok(ticketResponse);
        }

        [HttpPost("{id:int}/ready")]
        [Authorize(Roles = nameof(UserRole.Master))]
        public async Task<ActionResult<TicketResponse>> Ready(int id, [FromBody] ReadyTicketRequest ticketRequest,
            CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var masterId))
            {
                return Unauthorized();
            }

            var ticket = await dbContext.Tickets
                .SingleOrDefaultAsync(t => t.Id == id && t.MasterId == masterId, cancellationToken);

            if (ticket is null)
            {
                return NotFound();
            }

            if (ticket.Status != TicketStatus.InProgress)
            {
                return Conflict(new { message = "Заявка не находится в работе" });
            }

            var result = ticketRequest.Result?.Trim() ?? string.Empty;

            if (result.Length is < 1 or > 2000)
            {
                ModelState.AddModelError("result", "Укажите результат ремонта длиной от 1 до 2000 символов");

                return ValidationProblem(ModelState);
            }

            ticket.Result = result;
            ticket.Status = TicketStatus.Ready;

            var historyEntry = new TicketHistoryEntry
            {
                Ticket = ticket,
                ActorId = masterId,
                Status = ticket.Status,
                OccurredAt = DateTime.UtcNow
            };

            dbContext.TicketHistoryEntries.Add(historyEntry);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "Статус заявки уже изменился" });
            }

            var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

            return Ok(ticketResponse);
        }

        [HttpPost("{id:int}/issue")]
        [Authorize(Roles = nameof(UserRole.Master))]
        public async Task<ActionResult<TicketResponse>> Issue(int id, CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var masterId))
            {
                return Unauthorized();
            }

            var ticket = await dbContext.Tickets
                .SingleOrDefaultAsync(t => t.Id == id && t.MasterId == masterId, cancellationToken);

            if (ticket is null)
            {
                return NotFound();
            }

            if (ticket.Status != TicketStatus.Ready)
            {
                return Conflict(new { message = "Заявка не находится в статусе готовности к выдаче" });
            }

            ticket.Status = TicketStatus.Issued;

            var historyEntry = new TicketHistoryEntry
            {
                Ticket = ticket,
                ActorId = masterId,
                Status = ticket.Status,
                OccurredAt = DateTime.UtcNow
            };

            dbContext.TicketHistoryEntries.Add(historyEntry);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "Статус заявки уже изменился" });
            }

            var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

            return Ok(ticketResponse);
        }

        [HttpPost("{id:int}/cancel")]
        [Authorize(Roles = nameof(UserRole.Client))]
        public async Task<ActionResult<TicketResponse>> Cancel(int id, CancellationToken cancellationToken)
        {
            var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (!Guid.TryParse(subject, out var clientId))
            {
                return Unauthorized();
            }

            var ticket = await dbContext.Tickets
                .SingleOrDefaultAsync(t => t.Id == id && t.ClientId == clientId, cancellationToken);

            if (ticket is null)
            {
                return NotFound();
            }

            if (ticket.Status == TicketStatus.Cancelled)
            {
                return Conflict(new { message = "Заявка уже отменена" });
            }

            if (ticket.Status != TicketStatus.New)
            {
                return Conflict(new { message = "Отменить можно только новую заявку" });
            }

            ticket.Status = TicketStatus.Cancelled;
            var ticketHistoryEntry = new TicketHistoryEntry
            {
                ActorId = clientId,
                Ticket = ticket,
                Status = ticket.Status,
                OccurredAt = DateTime.UtcNow
            };

            dbContext.TicketHistoryEntries.Add(ticketHistoryEntry);

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "Состояние заявки изменилось. Обновите данные и повторите попытку." });
            }

            var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

            return Ok(ticketResponse);
        }

        private async Task<TicketResponse> BuildTicketResponseAsync(Ticket ticket, CancellationToken cancellationToken)
        {
            var masterName = ticket.MasterId.HasValue
                ? await dbContext.Users
                    .Where(u => u.Id == ticket.MasterId.Value)
                    .Select(u => u.FirstName)
                    .SingleOrDefaultAsync(cancellationToken)
                : null;

            var historyRows = await (
                from entry in dbContext.TicketHistoryEntries
                join author in dbContext.Users on entry.ActorId equals author.Id
                where entry.TicketId == ticket.Id
                orderby entry.OccurredAt, entry.Id
                select new { entry.OccurredAt, Author = author.FirstName, entry.Status }
            )
            .Select(h => new TicketHistoryEntryResponse
            {
                OccurredAt = h.OccurredAt,
                Author = h.Author,
                Status = h.Status.ToString()
            })
            .ToListAsync(cancellationToken);

            return new TicketResponse
            {
                Id = ticket.Id,
                DeviceModel = ticket.DeviceModel,
                Problem = ticket.Problem,
                Status = ticket.Status.ToString(),
                MasterName = masterName,
                Result = ticket.Result,
                CreatedAt = ticket.CreatedAt,
                History = historyRows
            };
        }
    }
}
