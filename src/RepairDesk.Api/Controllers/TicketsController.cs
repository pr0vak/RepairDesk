using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RepairDesk.Api.Common;
using RepairDesk.Api.Contracts.Common;
using RepairDesk.Api.Contracts.Tickets;
using RepairDesk.Api.Models;
using RepairDesk.Api.Services;

namespace RepairDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TicketsController(TicketService ticketService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [Authorize(Roles = $"{nameof(UserRole.Client)},{nameof(UserRole.Master)}")]
    public async Task<ActionResult<TicketResponse>> GetById(
        int id,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var isMaster = User.IsInRole(nameof(UserRole.Master));

        var result = await ticketService.GetByIdAsync(id, userId, isMaster, cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketNotFound => NotFound(),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Client))]
    public async Task<ActionResult<TicketResponse>> Create(
        [FromBody] CreateTicketRequest createTicketRequest,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var clientId))
        {
            return Unauthorized();
        }

        var deviceModel = createTicketRequest.DeviceModel;
        var problem = createTicketRequest.Problem;
        var result = await ticketService.CreateAsync(
            clientId,
            deviceModel,
            problem,
            cancellationToken
        );

        if (result.IsSuccess)
        {
            return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
        }

        if (result.ValidationErrors is not null)
        {
            return CheckValidationErrors<TicketResponse>(result.ValidationErrors);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketAuthorNotFound => Unauthorized(),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    [HttpGet("mine")]
    [Authorize(Roles = $"{nameof(UserRole.Client)},{nameof(UserRole.Master)}")]
    public async Task<ActionResult<PagedResponse<TicketListItemResponse>>> Mine(
        [FromQuery] GetMyTicketsRequest myTicketsRequest,
        CancellationToken cancellationToken = default
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            return Unauthorized();
        }

        var isMaster = User.IsInRole(nameof(UserRole.Master));

        var pagedResponse = await ticketService.GetMyTicketsAsync(
            userId,
            isMaster,
            myTicketsRequest.Status,
            myTicketsRequest.Page,
            myTicketsRequest.PageSize,
            cancellationToken
        );

        return Ok(pagedResponse);
    }

    [HttpGet("queue")]
    [Authorize(Roles = nameof(UserRole.Master))]
    public async Task<ActionResult<List<TicketListItemResponse>>> GetQueue(
        CancellationToken cancellationToken
    )
    {
        return Ok(await ticketService.GetQueueAsync(cancellationToken));
    }

    [HttpPost("{id:int}/claim")]
    [Authorize(Roles = nameof(UserRole.Master))]
    public async Task<ActionResult<TicketResponse>> Claim(
        int id,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var masterId))
        {
            return Unauthorized();
        }

        var result = await ticketService.ClaimAsync(id, masterId, cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketNotFound => NotFound(),
            ErrorType.TicketNotNew or ErrorType.TicketAlreadyModified => Conflict(
                new { message = "Заявка больше недоступна для назначения" }
            ),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    [HttpPost("{id:int}/ready")]
    [Authorize(Roles = nameof(UserRole.Master))]
    public async Task<ActionResult<TicketResponse>> Ready(
        int id,
        [FromBody] ReadyTicketRequest ticketRequest,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var masterId))
        {
            return Unauthorized();
        }

        var result = await ticketService.ReadyAsync(
            id,
            masterId,
            ticketRequest.Result,
            cancellationToken
        );

        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        if (result.ValidationErrors is not null)
        {
            return CheckValidationErrors<TicketResponse>(result.ValidationErrors);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketNotFound => NotFound(),
            ErrorType.TicketNotInProgress => Conflict(
                new { message = "Заявка не находится в работе" }
            ),
            ErrorType.TicketAlreadyModified => Conflict(
                new { message = "Статус заявки уже изменился" }
            ),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    [HttpPost("{id:int}/issue")]
    [Authorize(Roles = nameof(UserRole.Master))]
    public async Task<ActionResult<TicketResponse>> Issue(
        int id,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var masterId))
        {
            return Unauthorized();
        }

        var result = await ticketService.IssueAsync(id, masterId, cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketNotFound => NotFound(),
            ErrorType.TicketNotReady => Conflict(
                new { message = "Заявка не находится в статусе готовности к выдаче" }
            ),
            ErrorType.TicketAlreadyModified => Conflict(
                new { message = "Статус заявки уже изменился" }
            ),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = nameof(UserRole.Client))]
    public async Task<ActionResult<TicketResponse>> Cancel(
        int id,
        CancellationToken cancellationToken
    )
    {
        var subject = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var clientId))
        {
            return Unauthorized();
        }

        var result = await ticketService.CancelAsync(id, clientId, cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(result.Value);
        }

        return result.ErrorType switch
        {
            ErrorType.TicketNotFound => NotFound(),
            ErrorType.TicketAlreadyCancelled => Conflict(new { message = "Заявка уже отменена" }),
            ErrorType.TicketNotNew => Conflict(
                new { message = "Отменить можно только новую заявку" }
            ),
            ErrorType.TicketAlreadyModified => Conflict(
                new
                {
                    message = "Состояние заявки изменилось. Обновите данные и повторите попытку.",
                }
            ),
            _ => throw new InvalidOperationException(
                $"Необработанный тип ошибки: {result.ErrorType}"
            ),
        };
    }

    private ActionResult<T> CheckValidationErrors<T>(
        IReadOnlyDictionary<string, IReadOnlyList<string>> validationErrors
    )
    {
        foreach (var (keyError, messages) in validationErrors)
        {
            foreach (var message in messages)
            {
                ModelState.AddModelError(keyError, message);
            }
        }

        return ValidationProblem(ModelState);
    }
}
