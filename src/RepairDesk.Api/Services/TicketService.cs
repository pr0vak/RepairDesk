using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Common;
using RepairDesk.Api.Contracts.Common;
using RepairDesk.Api.Contracts.Tickets;
using RepairDesk.Api.Data;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.Services;

public class TicketService(RepairDeskDbContext dbContext)
{
    public async Task<Result<TicketResponse>> GetByIdAsync(
        int ticketId,
        Guid userId,
        bool isMaster,
        CancellationToken cancellationToken
    )
    {
        var ticket = await dbContext
            .Tickets.AsNoTracking()
            .SingleOrDefaultAsync(
                t => t.Id == ticketId && (isMaster ? t.MasterId == userId : t.ClientId == userId),
                cancellationToken
            );

        if (ticket is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotFound);
        }

        var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

        return Result<TicketResponse>.Success(ticketResponse);
    }

    public async Task<Result<TicketResponse>> CreateAsync(
        Guid clientId,
        string? deviceModel,
        string? problem,
        CancellationToken cancellationToken
    )
    {
        var validationErrors = new Dictionary<string, List<string>>();
        var normalizedDeviceModel = deviceModel?.Trim() ?? string.Empty;
        var normalizedProblem = problem?.Trim() ?? string.Empty;

        if (normalizedDeviceModel.Length is < 1 or > 120)
        {
            validationErrors["deviceModel"] =
            [
                "Укажите модель устройства длиной от 1 до 120 символов.",
            ];
        }

        if (normalizedProblem.Length is < 1 or > 2000)
        {
            validationErrors["problem"] =
            [
                "Укажите описание проблемы длиной от 1 до 2000 символов.",
            ];
        }

        if (validationErrors.Count != 0)
        {
            return Result<TicketResponse>.ValidationFailure(validationErrors);
        }

        var authorName = await dbContext
            .Users.Where(user => user.Id == clientId)
            .Select(user => user.FirstName)
            .SingleOrDefaultAsync(cancellationToken);

        if (authorName is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketAuthorNotFound);
        }

        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            ClientId = clientId,
            DeviceModel = normalizedDeviceModel,
            Problem = normalizedProblem,
            CreatedAt = now,
        };
        var ticketHistoryEntry = new TicketHistoryEntry
        {
            Ticket = ticket,
            ActorId = clientId,
            Status = ticket.Status,
            OccurredAt = now,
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
            History =
            [
                new()
                {
                    OccurredAt = now,
                    Author = authorName,
                    Status = ticket.Status.ToString(),
                },
            ],
        };

        return Result<TicketResponse>.Success(ticketResponse);
    }

    public async Task<Result<TicketResponse>> ClaimAsync(
        int ticketId,
        Guid masterId,
        CancellationToken cancellationToken
    )
    {
        var ticket = await dbContext.Tickets.SingleOrDefaultAsync(
            t => t.Id == ticketId,
            cancellationToken
        );

        if (ticket is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotFound);
        }

        if (ticket.Status != TicketStatus.New)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotNew);
        }

        ticket.MasterId = masterId;
        ticket.Status = TicketStatus.InProgress;

        return await SaveTicketChangesAsync(ticket, masterId, cancellationToken);
    }

    public async Task<Result<TicketResponse>> ReadyAsync(
        int ticketId,
        Guid masterId,
        string? result,
        CancellationToken cancellationToken
    )
    {
        var ticket = await dbContext.Tickets.SingleOrDefaultAsync(
            t => t.Id == ticketId && t.MasterId == masterId,
            cancellationToken
        );

        if (ticket is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotFound);
        }

        if (ticket.Status != TicketStatus.InProgress)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotInProgress);
        }

        var normalizedResult = result?.Trim() ?? string.Empty;

        if (normalizedResult.Length is < 1 or > 2000)
        {
            var validationErrors = new Dictionary<string, List<string>>
            {
                ["result"] = ["Укажите результат ремонта длиной от 1 до 2000 символов."],
            };

            return Result<TicketResponse>.ValidationFailure(validationErrors);
        }

        ticket.Result = normalizedResult;
        ticket.Status = TicketStatus.Ready;

        return await SaveTicketChangesAsync(ticket, masterId, cancellationToken);
    }

    public async Task<Result<TicketResponse>> IssueAsync(
        int ticketId,
        Guid masterId,
        CancellationToken cancellationToken
    )
    {
        var ticket = await dbContext.Tickets.SingleOrDefaultAsync(
            t => t.Id == ticketId && t.MasterId == masterId,
            cancellationToken
        );

        if (ticket is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotFound);
        }

        if (ticket.Status != TicketStatus.Ready)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotReady);
        }

        ticket.Status = TicketStatus.Issued;

        return await SaveTicketChangesAsync(ticket, masterId, cancellationToken);
    }

    public async Task<Result<TicketResponse>> CancelAsync(
        int ticketId,
        Guid clientId,
        CancellationToken cancellationToken
    )
    {
        var ticket = await dbContext.Tickets.SingleOrDefaultAsync(
            t => t.Id == ticketId && t.ClientId == clientId,
            cancellationToken
        );

        if (ticket is null)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotFound);
        }

        if (ticket.Status == TicketStatus.Cancelled)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketAlreadyCancelled);
        }

        if (ticket.Status != TicketStatus.New)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketNotNew);
        }

        ticket.Status = TicketStatus.Cancelled;

        return await SaveTicketChangesAsync(ticket, clientId, cancellationToken);
    }

    public async Task<PagedResponse<TicketListItemResponse>> GetMyTicketsAsync(
        Guid userId,
        bool isMaster,
        TicketStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        var query = dbContext
            .Tickets.AsNoTracking()
            .Where(t => isMaster ? t.MasterId == userId : t.ClientId == userId);

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = (page - 1) * (long)pageSize;

        var items = new List<TicketListItemResponse>();

        if (offset < totalCount)
        {
            items = await query
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .Select(t => new TicketListItemResponse
                {
                    Id = t.Id,
                    DeviceModel = t.DeviceModel,
                    Problem = t.Problem,
                    Status = t.Status.ToString(),
                    CreatedAt = t.CreatedAt,
                })
                .ToListAsync(cancellationToken);
        }

        return new PagedResponse<TicketListItemResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        };
    }

    public async Task<List<TicketListItemResponse>> GetQueueAsync(
        CancellationToken cancellationToken
    )
    {
        return await dbContext
            .Tickets.AsNoTracking()
            .Where(t => t.Status == TicketStatus.New)
            .OrderBy(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .Select(t => new TicketListItemResponse
            {
                Id = t.Id,
                DeviceModel = t.DeviceModel,
                Problem = t.Problem,
                Status = t.Status.ToString(),
                CreatedAt = t.CreatedAt,
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<TicketResponse> BuildTicketResponseAsync(
        Ticket ticket,
        CancellationToken cancellationToken
    )
    {
        var masterName = ticket.MasterId.HasValue
            ? await dbContext
                .Users.Where(u => u.Id == ticket.MasterId.Value)
                .Select(u => u.FirstName)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        var historyRows = await (
            from entry in dbContext.TicketHistoryEntries
            join author in dbContext.Users on entry.ActorId equals author.Id
            where entry.TicketId == ticket.Id
            orderby entry.OccurredAt, entry.Id
            select new
            {
                entry.OccurredAt,
                Author = author.FirstName,
                entry.Status,
            }
        )
            .Select(h => new TicketHistoryEntryResponse
            {
                OccurredAt = h.OccurredAt,
                Author = h.Author,
                Status = h.Status.ToString(),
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
            History = historyRows,
        };
    }

    private async Task<Result<TicketResponse>> SaveTicketChangesAsync(
        Ticket ticket,
        Guid actorId,
        CancellationToken cancellationToken
    )
    {
        var historyEntry = new TicketHistoryEntry
        {
            Ticket = ticket,
            ActorId = actorId,
            Status = ticket.Status,
            OccurredAt = DateTime.UtcNow,
        };

        dbContext.TicketHistoryEntries.Add(historyEntry);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<TicketResponse>.Failure(ErrorType.TicketAlreadyModified);
        }

        var ticketResponse = await BuildTicketResponseAsync(ticket, cancellationToken);

        return Result<TicketResponse>.Success(ticketResponse);
    }
}
