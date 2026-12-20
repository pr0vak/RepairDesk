namespace RepairDesk.Api.Common;

public enum ErrorType
{
    TicketNotFound,
    TicketNotInProgress,
    TicketNotReady,
    TicketNotNew,
    TicketAlreadyModified,
    TicketAlreadyCancelled,
    TicketAuthorNotFound
}
