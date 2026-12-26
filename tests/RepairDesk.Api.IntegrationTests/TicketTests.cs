using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using RepairDesk.Api.Contracts.Auth;
using RepairDesk.Api.Contracts.Common;
using RepairDesk.Api.Contracts.Tickets;
using RepairDesk.Api.IntegrationTests.Infrastructure;
using RepairDesk.Api.Models;

namespace RepairDesk.Api.IntegrationTests;

public class TicketTests(RepairDeskWebApplicationFactory factory)
    : IClassFixture<RepairDeskWebApplicationFactory>
{
    [Fact]
    public async Task CreateTicket_WithValidData_ReturnsCreated()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var deviceModel = "Ноутбук";
        var problem = "Не запускается после перезагрузки.";

        // Act
        var ticket = await CreateTicketAsync(deviceModel, problem, annaToken);

        // Assert
        Assert.Equal(nameof(TicketStatus.New), ticket.Status);
        Assert.Equal(problem, ticket.Problem);
        Assert.Equal(deviceModel, ticket.DeviceModel);
        var entry = Assert.Single(ticket.History);
        Assert.Equal(nameof(TicketStatus.New), entry.Status);
    }

    [Fact]
    public async Task GetTicketById_WhenTicketBelongsToAnotherClient_ReturnsNotFound()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        var deviceModel = "Ноутбук";
        var problem = "Не запускается после перезагрузки.";
        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        var dmitryToken = await LoginAsync("dmitry", TestUsers.DmitryPassword);

        // Act
        using var getTicketAnnaResponse = await SendGetTicketByIdRequestAsync(
            createdTicket.Id,
            annaToken
        );
        using var getTicketDmitryResponse = await SendGetTicketByIdRequestAsync(
            createdTicket.Id,
            dmitryToken
        );

        // Assert
        Assert.Equal(HttpStatusCode.OK, getTicketAnnaResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, getTicketDmitryResponse.StatusCode);
    }

    [Fact]
    public async Task CreateTicket_WhenUserIsMaster_ReturnsForbidden()
    {
        // Arrange
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var deviceModel = "Ноутбук";
        var problem = "Не запускается после перезагрузки.";

        // Act
        using var response = await SendCreateTicketRequestAsync(deviceModel, problem, ivanToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateTicket_WithoutAuthorization_ReturnsUnauthorized()
    {
        // Arrange
        var deviceModel = "Ноутбук";
        var problem = "Не запускается после перезагрузки.";

        // Act
        using var response = await SendCreateTicketRequestAsync(deviceModel, problem);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null, "Корректное описание")]
    [InlineData("", "Корректное описание")]
    [InlineData(" ", "Корректное описание")]
    [InlineData("Корректная модель", null)]
    [InlineData("Корректная модель", "")]
    [InlineData("Корректная модель", " ")]
    public async Task CreateTicket_WithInvalidData_ReturnsBadRequest(
        string? deviceModel,
        string? problem
    )
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        // Act
        using var response = await SendCreateTicketRequestAsync(deviceModel, problem, annaToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(GetTicketBoundaryCases))]
    public async Task CreateTicket_WithBoundaryLengths_ReturnsExpectedStatus(
        string deviceModel,
        string problem,
        HttpStatusCode expectedStatus
    )
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        // Act
        using var response = await SendCreateTicketRequestAsync(deviceModel, problem, annaToken);

        // Assert
        Assert.Equal(expectedStatus, response.StatusCode);
    }

    [Fact]
    public async Task GetMyTickets_WhenAnotherClientHasTickets_ReturnsOnlyOwnTickets()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var dmitryToken = await LoginAsync("dmitry", TestUsers.DmitryPassword);
        var deviceModel = "Ноутбук";
        var problem = "Описание";
        var annaTicket = await CreateTicketAsync(deviceModel, problem, annaToken);
        var dmitryTicket = await CreateTicketAsync(deviceModel, problem, dmitryToken);

        // Act
        var pagedResponse = await GetMyTicketsAsync(annaToken);

        // Assert
        Assert.Contains(pagedResponse.Items, t => t.Id == annaTicket.Id);
        Assert.DoesNotContain(pagedResponse.Items, t => t.Id == dmitryTicket.Id);
    }

    [Fact]
    public async Task Ticket_WhenRepairLifecycleCompleted_ReturnsIssuedWithFullHistory()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var deviceModel = "Ноутбук";
        var problem = "Описание";
        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        var ivanTickets = await GetQueueAsync(ivanToken);
        Assert.Contains(ivanTickets, t => t.Id == createdTicket.Id);

        var result = "Результат работы.";
        await ClaimTicketAsync(createdTicket.Id, ivanToken);

        await ReadyTicketAsync(createdTicket.Id, result, ivanToken);

        await IssueTicketAsync(createdTicket.Id, ivanToken);

        // Act
        var ticket = await GetTicketByIdAsync(createdTicket.Id, annaToken);

        // Assert
        Assert.Equal("Иван", ticket.MasterName);
        Assert.Equal(result, ticket.Result);
        Assert.Equal(nameof(TicketStatus.Issued), ticket.Status);

        var history = ticket.History;
        Assert.Collection(
            history,
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.New), entry.Status);
                Assert.Equal("Анна", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.InProgress), entry.Status);
                Assert.Equal("Иван", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.Ready), entry.Status);
                Assert.Equal("Иван", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.Issued), entry.Status);
                Assert.Equal("Иван", entry.Author);
            }
        );
    }

    [Fact]
    public async Task ClaimTicket_WhenTwoMastersClaimConcurrently_OnlyOneSucceeds()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);
        var olgaToken = await LoginAsync("olga", TestUsers.OlgaPassword);

        var deviceModel = "Ноутбук";
        var problem = "Описание";

        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        // Act
        var ivanClaimTicketTask = SendClaimTicketRequestAsync(createdTicket.Id, ivanToken);
        var olgaClaimTicketTask = SendClaimTicketRequestAsync(createdTicket.Id, olgaToken);

        var results = await Task.WhenAll(ivanClaimTicketTask, olgaClaimTicketTask);
        using var ivanResponse = results[0];
        using var olgaResponse = results[1];

        // Assert
        var winResponse = Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        var winName = ReferenceEquals(winResponse, ivanResponse) ? "Иван" : "Ольга";
        var ticket = await GetTicketByIdAsync(createdTicket.Id, annaToken);
        Assert.Equal(nameof(TicketStatus.InProgress), ticket.Status);
        Assert.Equal(winName, ticket.MasterName);
        var history = ticket.History;
        Assert.Collection(
            history,
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.New), entry.Status);
                Assert.Equal("Анна", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.InProgress), entry.Status);
                Assert.Equal(winName, entry.Author);
            }
        );
    }

    [Fact]
    public async Task CancelTicket_WhenOwnerCancelsNewTicket_ReturnsCancelled()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var deviceModel = "model";
        var problem = "problem";
        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        // Act
        var cancelledTicket = await CancelTicketAsync(createdTicket.Id, annaToken);

        // Assert
        Assert.Null(cancelledTicket.MasterName);
        Assert.Null(cancelledTicket.Result);

        var history = cancelledTicket.History;
        Assert.Collection(
            history,
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.New), entry.Status);
                Assert.Equal("Анна", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.Cancelled), entry.Status);
                Assert.Equal("Анна", entry.Author);
            }
        );

        var ivanTickets = await GetQueueAsync(ivanToken);
        Assert.DoesNotContain(ivanTickets, t => t.Id == createdTicket.Id);
        var pagedResponse = await GetMyTicketsAsync(annaToken);
        Assert.Contains(pagedResponse.Items, t =>
            t.Id == createdTicket.Id && t.Status == nameof(TicketStatus.Cancelled)
        );
    }

    [Fact]
    public async Task CancelTicket_WhenTicketBelongsToAnotherClient_ReturnsNotFound()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var dmitryToken = await LoginAsync("dmitry", TestUsers.DmitryPassword);

        var deviceModel = "device";
        var problem = "problem";
        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        // Act
        using var dmitryCancelTicketResponse = await SendCancelTicketRequestAsync(
            createdTicket.Id,
            dmitryToken
        );
        Assert.Equal(HttpStatusCode.NotFound, dmitryCancelTicketResponse.StatusCode);
        var annaTicket = await GetTicketByIdAsync(createdTicket.Id, annaToken);

        // Assert
        Assert.NotNull(annaTicket);
        Assert.Equal(nameof(TicketStatus.New), annaTicket.Status);
    }

    [Fact]
    public async Task CancelTicket_WhenUserIsMaster_ReturnsForbidden()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var deviceModel = "device";
        var problem = "problem";
        var createdTicket = await CreateTicketAsync(deviceModel, problem, annaToken);

        // Act
        using var ivanCancelTicketResponse = await SendCancelTicketRequestAsync(
            createdTicket.Id,
            ivanToken
        );

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, ivanCancelTicketResponse.StatusCode);
    }

    [Fact]
    public async Task CancelTicket_WhenTicketAlreadyCancelled_ReturnsConflict()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);

        var deviceModel = "device";
        var problem = "problem";
        var created = await CreateTicketAsync(deviceModel, problem, token);
        await CancelTicketAsync(created.Id, token);

        // Act
        using var secondResponse = await SendCancelTicketRequestAsync(created.Id, token);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);

        // Assert
        var ticket = await GetTicketByIdAsync(created.Id, token);
        var history = ticket.History;
        Assert.Collection(
            history,
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.New), entry.Status);
                Assert.Equal("Анна", entry.Author);
            },
            entry =>
            {
                Assert.Equal(nameof(TicketStatus.Cancelled), entry.Status);
                Assert.Equal("Анна", entry.Author);
            }
        );
    }

    [Fact]
    public async Task CancelTicket_WhenTicketIsInProgress_ReturnsConflict()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var deviceModel = "device";
        var problem = "problem";
        var created = await CreateTicketAsync(deviceModel, problem, annaToken);

        await ClaimTicketAsync(created.Id, ivanToken);

        // Act
        using var annaCancelTicketResponse = await SendCancelTicketRequestAsync(
            created.Id,
            annaToken
        );

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, annaCancelTicketResponse.StatusCode);

        var inProgressTicket = await GetTicketByIdAsync(created.Id, ivanToken);
        Assert.Equal(nameof(TicketStatus.InProgress), inProgressTicket.Status);
        Assert.Equal("Иван", inProgressTicket.MasterName);
    }

    [Fact]
    public async Task Ticket_WhenClaimAndCancelOccurConcurrently_OnlyOneSucceeds()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var device = "device";
        var problem = "problem";
        var created = await CreateTicketAsync(device, problem, annaToken);

        // Act
        var annaTask = SendCancelTicketRequestAsync(created.Id, annaToken);
        var ivanTask = SendClaimTicketRequestAsync(created.Id, ivanToken);

        var result = await Task.WhenAll(annaTask, ivanTask);

        // Assert
        using var annaResponse = result[0];
        using var ivanResponse = result[1];
        var winResponse = Assert.Single(result, t => t.StatusCode == HttpStatusCode.OK);
        Assert.Single(result, t => t.StatusCode == HttpStatusCode.Conflict);

        var ticket = await GetTicketByIdAsync(created.Id, annaToken);

        var history = ticket.History;
        Assert.Equal(2, history.Count);
        Assert.Equal(nameof(TicketStatus.New), history[0].Status);
        Assert.Equal("Анна", history[0].Author);

        if (winResponse == annaResponse)
        {
            Assert.Equal(nameof(TicketStatus.Cancelled), ticket.Status);
            Assert.Null(ticket.MasterName);
            Assert.Equal(nameof(TicketStatus.Cancelled), history[1].Status);
            Assert.Equal("Анна", history[1].Author);
        }
        else
        {
            Assert.Equal(nameof(TicketStatus.InProgress), ticket.Status);
            Assert.Equal("Иван", ticket.MasterName);
            Assert.Equal(nameof(TicketStatus.InProgress), history[1].Status);
            Assert.Equal("Иван", history[1].Author);
        }
    }

    [Fact]
    public async Task CreateTicket_WithMultipleInvalidFields_ReturnsAllValidationErrors()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);
        var device = "";
        var problem = "";

        // Act
        using var response = await SendCreateTicketRequestAsync(device, problem, token);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var details = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(details);

        var errors = details.Errors;
        Assert.Contains("deviceModel", errors.Keys);
        Assert.Contains("problem", errors.Keys);

        var errorDeviceModel = Assert.Single(errors["deviceModel"]);
        var errorProblem = Assert.Single(errors["problem"]);
        Assert.Equal("Укажите модель устройства длиной от 1 до 120 символов.", errorDeviceModel);
        Assert.Equal("Укажите описание проблемы длиной от 1 до 2000 символов.", errorProblem);
    }

    [Theory]
    [MemberData(nameof(GetResultBoundaryCases))]
    public async Task ReadyTicket_WithBoundaryResultLengths_ReturnsExpectedStatus(
        string? value,
        HttpStatusCode expectedStatusCode
    )
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        var device = "device";
        var problem = "problem";
        var created = await CreateTicketAsync(device, problem, annaToken);

        await ClaimTicketAsync(created.Id, ivanToken);

        // Act
        using var response = await SendReadyTicketRequestAsync(created.Id, value, ivanToken);

        // Assert
        Assert.Equal(expectedStatusCode, response.StatusCode);
    }

    [Fact]
    public async Task GetMyTickets_WhenClientFiltersByStatus_ReturnsOnlyOwnMatchingTickets()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var dmitryToken = await LoginAsync("dmitry", TestUsers.DmitryPassword);

        var device = "device";
        var problem = "problem";
        var firstAnnaTicketTask = CreateTicketAsync(device, problem, annaToken);
        var secondAnnaTicketTask = CreateTicketAsync(device, problem, annaToken);
        var firstDmitryTicketTask = CreateTicketAsync(device, problem, dmitryToken);
        var tickets = await Task.WhenAll(
            firstAnnaTicketTask,
            secondAnnaTicketTask,
            firstDmitryTicketTask
        );

        var closedAnnaTicketTask = CancelTicketAsync(tickets[0].Id, annaToken);
        var closedDmitryTicketTask = CancelTicketAsync(tickets[2].Id, dmitryToken);
        await Task.WhenAll(closedAnnaTicketTask, closedDmitryTicketTask);

        // Act
        var pagedResponse = await GetMyTicketsAsync(annaToken, "Cancelled");

        // Assert
        var closedAnnaTicketId = tickets[0].Id;
        var closedDmitryTicketId = tickets[2].Id;
        Assert.Contains(pagedResponse.Items, t => t.Id == closedAnnaTicketId);
        Assert.DoesNotContain(pagedResponse.Items, t => t.Id == tickets[1].Id);
        Assert.DoesNotContain(pagedResponse.Items, t => t.Id == closedDmitryTicketId);
        Assert.All(pagedResponse.Items, ticket =>
            Assert.Equal(nameof(TicketStatus.Cancelled), ticket.Status)
        );
    }

    [Fact]
    public async Task GetMyTickets_WhenMasterFiltersByStatus_ReturnsOnlyOwnMatchingTickets()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);
        var olgaToken = await LoginAsync("olga", TestUsers.OlgaPassword);

        var device = "device";
        var problem = "problem";
        var firstTicket = await CreateTicketAsync(device, problem, annaToken);
        var secondTicket = await CreateTicketAsync(device, problem, annaToken);
        var thirdTicket = await CreateTicketAsync(device, problem, annaToken);

        await ClaimTicketAsync(firstTicket.Id, ivanToken);
        await ClaimTicketAsync(secondTicket.Id, ivanToken);
        await ClaimTicketAsync(thirdTicket.Id, olgaToken);

        await ReadyTicketAsync(secondTicket.Id, "result", ivanToken);

        // Act
        var readyIvanTickets = await GetMyTicketsAsync(ivanToken, "Ready");
        var inProgressIvanTickets = await GetMyTicketsAsync(ivanToken, "InProgress");
        var inProgressOlgaTickets = await GetMyTicketsAsync(olgaToken, "InProgress");

        // Assert
        Assert.Contains(readyIvanTickets.Items, t => t.Id == secondTicket.Id);
        Assert.DoesNotContain(readyIvanTickets.Items, t =>
            t.Id == firstTicket.Id || t.Id == thirdTicket.Id
        );
        Assert.Contains(inProgressIvanTickets.Items, t => t.Id == firstTicket.Id);
        Assert.DoesNotContain(inProgressIvanTickets.Items, t => t.Id == thirdTicket.Id);
        Assert.Contains(inProgressOlgaTickets.Items, t => t.Id == thirdTicket.Id);
        Assert.DoesNotContain(inProgressOlgaTickets.Items, t => t.Id == firstTicket.Id);
    }

    [Fact]
    public async Task GetMyTickets_WhenNoTicketsMatchStatus_ReturnsEmptyList()
    {
        // Arrange
        var ivanToken = await LoginAsync("ivan", TestUsers.IvanPassword);

        // Act
        var newIvanTickets = await GetMyTicketsAsync(ivanToken, "New");

        // Assert
        Assert.Empty(newIvanTickets.Items);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("999")]
    public async Task GetMyTickets_WithInvalidStatus_ReturnsBadRequest(string value)
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        // Act
        using var filteredTicketsResponse = await SendGetMyTicketsRequestAsync(annaToken, value);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, filteredTicketsResponse.StatusCode);
        var problemErrors =
            await filteredTicketsResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problemErrors);
        Assert.Contains("status", problemErrors.Errors.Keys);
    }

    [Fact]
    public async Task GetMyTickets_WhenFirstPageRequested_ReturnsNewestTickets()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        var device = "device";
        var problem = "problem";
        await CreateTicketAsync(device, problem, annaToken);
        var secondTicket = await CreateTicketAsync(device, problem, annaToken);
        var thirdTicket = await CreateTicketAsync(device, problem, annaToken);

        var page = 1;
        var pageSize = 2;

        // Act
        var pagedResponse = await GetMyTicketsAsync(annaToken, page: page, pageSize: pageSize);

        // Assert
        Assert.Equal(page, pagedResponse.Page);
        Assert.Equal(pageSize, pagedResponse.PageSize);
        Assert.Collection(
            pagedResponse.Items,
            item =>
            {
                Assert.Equal(thirdTicket.Id, item.Id);
            },
            item =>
            {
                Assert.Equal(secondTicket.Id, item.Id);
            }
        );
        Assert.False(pagedResponse.HasPreviousPage);
        Assert.True(pagedResponse.HasNextPage);
        Assert.True(pagedResponse.TotalCount >= 3);
        Assert.True(pagedResponse.TotalPages >= 2);
    }

    [Fact]
    public async Task GetMyTickets_WhenSecondPageRequested_ReturnsNewestTickets()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        var device = "device";
        var problem = "problem";
        var firstTicket = await CreateTicketAsync(device, problem, annaToken);
        var secondTicket = await CreateTicketAsync(device, problem, annaToken);
        var thirdTicket = await CreateTicketAsync(device, problem, annaToken);

        var page = 2;
        var pageSize = 2;

        // Act
        var pagedResponse = await GetMyTicketsAsync(annaToken, page: page, pageSize: pageSize);

        // Assert
        Assert.Equal(page, pagedResponse.Page);
        Assert.Equal(pageSize, pagedResponse.PageSize);
        Assert.Equal(firstTicket.Id, pagedResponse.Items.FirstOrDefault()?.Id);
        Assert.True(pagedResponse.HasPreviousPage);
        Assert.DoesNotContain(pagedResponse.Items, t => t.Id == secondTicket.Id || t.Id == thirdTicket.Id);
    }

    [Fact]
    public async Task GetMyTickets_WhenOffsetExceedsIntRange_ReturnsEmptyPage()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);

        await CreateTicketAsync("device", "problem", token);

        var page = 1_073_741_825;
        var pageSize = 4;

        // Act
        var pagedResponse = await GetMyTicketsAsync(token, null, page, pageSize);

        // Assert
        Assert.Empty(pagedResponse.Items);
        Assert.Equal(page, pagedResponse.Page);
        Assert.Equal(pageSize, pagedResponse.PageSize);
        Assert.True(pagedResponse.TotalCount >= 1);
        Assert.False(pagedResponse.HasNextPage);
    }

    [Theory]
    [InlineData(0, null, "page")]
    [InlineData(-1, null, "page")]
    [InlineData(null, 0, "pageSize")]
    [InlineData(null, 101, "pageSize")]
    public async Task GetMyTickets_WithInvalidPagination_ReturnsBadRequest(int? page, int? pageSize, string keyError)
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        await CreateTicketAsync("device", "problem", annaToken);

        // Act
        using var response = await SendGetMyTicketsRequestAsync(annaToken, null, page, pageSize);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(errors);
        Assert.Contains(errors.Errors, pair => pair.Key == keyError);
    }

    [Fact]
    public async Task GetMyTickets_WithNonNumericPage_ReturnsBadRequest()
    {
        // Arrange
        var annaToken = await LoginAsync("anna", TestUsers.AnnaPassword);

        await CreateTicketAsync("device", "problem", annaToken);

        var client = CreateClient(annaToken);

        // Act
        using var response = await client.GetAsync("/api/tickets/mine?page=abc");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(errors);
        Assert.Contains(errors.Errors, pair => pair.Key == "page");
    }


    [Fact]
    public async Task GetMyTickets_WithoutPaginationParameters_UsesDefaultPagination()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);

        // Act
        var pagedResponse = await GetMyTicketsAsync(token);

        // Assert
        Assert.Equal(1, pagedResponse.Page);
        Assert.Equal(20, pagedResponse.PageSize);
        Assert.False(pagedResponse.HasPreviousPage);
    }

    [Fact]
    public async Task GetMyTickets_WhenPageRequested_ReturnsPaginationMetadataInJson()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);

        var created = await CreateTicketAsync("device", "problem", token);

        var page = 1;
        var pageSize = 1;

        // Act
        using var response = await SendGetMyTicketsRequestAsync(token, null, page, pageSize);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var jsonDocument = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(jsonDocument);

        var rootElement = jsonDocument.RootElement;
        var totalPages = rootElement.GetProperty("totalPages").GetInt32();
        var totalCount = rootElement.GetProperty("totalCount").GetInt32();
        var hasPreviousPage = rootElement.GetProperty("hasPreviousPage").GetBoolean();
        var hasNextPage = rootElement.GetProperty("hasNextPage").GetBoolean();

        Assert.Equal(totalPages, totalCount);
        Assert.False(hasPreviousPage);
        Assert.Equal(hasNextPage, totalCount > 1);
        Assert.True(totalCount >= 1);
    }

    [Fact]
    public async Task GetMyTickets_WhenPagingWithStatusFilter_ReturnsPageAndTotalCountForMatchingTickets()
    {
        // Arrange
        var token = await LoginAsync("anna", TestUsers.AnnaPassword);

        var cancelledTicketsBeforeCreate = await GetMyTicketsAsync(token, "cancelled");
        var countCancelledTicketBeforeCreate = cancelledTicketsBeforeCreate.TotalCount;

        var firstTicket = await CreateTicketAsync("device", "problem", token);
        var secondTicket = await CreateTicketAsync("device", "problem", token);
        await CreateTicketAsync("device", "problem", token);

        await CancelTicketAsync(firstTicket.Id, token);
        await CancelTicketAsync(secondTicket.Id, token);

        var page = 1;
        var pageSize = 1;

        // Act
        var cancelledTicketsAfterCreate = await GetMyTicketsAsync(token, "cancelled", page, pageSize);

        // Assert
        Assert.Equal(countCancelledTicketBeforeCreate + 2, cancelledTicketsAfterCreate.TotalCount);

        var ticket = Assert.Single(cancelledTicketsAfterCreate.Items);
        Assert.Equal(nameof(TicketStatus.Cancelled), ticket.Status);
    }

    private async Task<string> LoginAsync(string login, string password)
    {
        using var client = CreateClient();

        var request = new LoginRequest { Login = login, Password = password };

        using var loginResponse = await client.PostAsJsonAsync("/api/auth/login", request);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var result = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));

        return result.AccessToken;
    }

    private async Task<TicketResponse> CreateTicketAsync(
        string deviceModel,
        string problem,
        string token
    )
    {
        using var response = await SendCreateTicketRequestAsync(deviceModel, problem, token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var createdTicket = await response.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(createdTicket);
        Assert.True(createdTicket.Id > 0);
        Assert.Equal(nameof(TicketStatus.New), createdTicket.Status);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal(
            $"/api/tickets/{createdTicket.Id}",
            response.Headers.Location.AbsolutePath,
            ignoreCase: true
        );

        return createdTicket;
    }

    private async Task<HttpResponseMessage> SendCreateTicketRequestAsync(
        string? deviceModel,
        string? problem,
        string? token = null
    )
    {
        using var client = CreateClient(token);

        var request = new CreateTicketRequest { DeviceModel = deviceModel, Problem = problem };

        return await client.PostAsJsonAsync("/api/tickets", request);
    }

    private async Task<TicketResponse> GetTicketByIdAsync(int id, string token)
    {
        using var ticketResponse = await SendGetTicketByIdRequestAsync(id, token);

        Assert.Equal(HttpStatusCode.OK, ticketResponse.StatusCode);

        var ticket = await ticketResponse.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(ticket);
        Assert.Equal(id, ticket.Id);

        return ticket;
    }

    private async Task<HttpResponseMessage> SendGetTicketByIdRequestAsync(
        int id,
        string? token = null
    )
    {
        using var client = CreateClient(token);

        return await client.GetAsync($"/api/tickets/{id}");
    }

    private async Task<PagedResponse<TicketListItemResponse>> GetMyTicketsAsync(
        string token,
        string? status = null,
        int? page = null,
        int? pageSize = null
    )
    {
        using var ticketsResponse = await SendGetMyTicketsRequestAsync(
            token,
            status,
            page,
            pageSize
        );
        Assert.Equal(HttpStatusCode.OK, ticketsResponse.StatusCode);

        var pagedResponse = await ticketsResponse.Content.ReadFromJsonAsync<
            PagedResponse<TicketListItemResponse>
        >();
        Assert.NotNull(pagedResponse);

        return pagedResponse;
    }

    private async Task<HttpResponseMessage> SendGetMyTicketsRequestAsync(
        string token,
        string? status = null,
        int? page = null,
        int? pageSize = null
    )
    {
        using var client = CreateClient(token);

        var url = "/api/tickets/mine";
        var queryParams = new Dictionary<string, string?>
        {
            ["status"] = status,
            ["page"] = page?.ToString(),
            ["pageSize"] = pageSize?.ToString(),
        };

        return await client.GetAsync(QueryHelpers.AddQueryString(url, queryParams));
    }

    private async Task<List<TicketListItemResponse>> GetQueueAsync(string token)
    {
        using var client = CreateClient(token);

        using var ticketsResponse = await client.GetAsync("/api/tickets/queue");
        Assert.Equal(HttpStatusCode.OK, ticketsResponse.StatusCode);

        var tickets = await ticketsResponse.Content.ReadFromJsonAsync<
            List<TicketListItemResponse>
        >();
        Assert.NotNull(tickets);

        return tickets;
    }

    private async Task<TicketResponse> ClaimTicketAsync(int id, string token)
    {
        using var claimTicketResponse = await SendClaimTicketRequestAsync(id, token);
        Assert.Equal(HttpStatusCode.OK, claimTicketResponse.StatusCode);

        var claimTicket = await claimTicketResponse.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(claimTicket);
        Assert.Equal(nameof(TicketStatus.InProgress), claimTicket.Status);
        Assert.Equal(id, claimTicket.Id);

        return claimTicket;
    }

    private async Task<HttpResponseMessage> SendClaimTicketRequestAsync(int id, string? token)
    {
        using var client = CreateClient(token);

        return await client.PostAsync($"/api/tickets/{id}/claim", null);
    }

    private async Task<HttpResponseMessage> SendCancelTicketRequestAsync(int id, string? token)
    {
        using var client = CreateClient(token);

        return await client.PostAsync($"/api/tickets/{id}/cancel", null);
    }

    private async Task<TicketResponse> CancelTicketAsync(int id, string token)
    {
        using var response = await SendCancelTicketRequestAsync(id, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var ticket = await response.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(ticket);
        Assert.Equal(id, ticket.Id);
        Assert.Equal(nameof(TicketStatus.Cancelled), ticket.Status);

        return ticket;
    }

    private async Task<HttpResponseMessage> SendReadyTicketRequestAsync(
        int id,
        string? result,
        string? token = null
    )
    {
        using var client = CreateClient(token);

        var request = new ReadyTicketRequest { Result = result };

        return await client.PostAsJsonAsync($"/api/tickets/{id}/ready", request);
    }

    private async Task<TicketResponse> ReadyTicketAsync(int id, string? result, string token)
    {
        using var readyTicketResponse = await SendReadyTicketRequestAsync(id, result, token);

        Assert.Equal(HttpStatusCode.OK, readyTicketResponse.StatusCode);

        var readyTicket = await readyTicketResponse.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(readyTicket);
        Assert.Equal(nameof(TicketStatus.Ready), readyTicket.Status);
        Assert.Equal(id, readyTicket.Id);

        return readyTicket;
    }

    private async Task<TicketResponse> IssueTicketAsync(int id, string token)
    {
        using var client = CreateClient(token);

        using var issuedTicketResponse = await client.PostAsync($"/api/tickets/{id}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issuedTicketResponse.StatusCode);

        var issuedTicket = await issuedTicketResponse.Content.ReadFromJsonAsync<TicketResponse>();
        Assert.NotNull(issuedTicket);
        Assert.Equal(nameof(TicketStatus.Issued), issuedTicket.Status);
        Assert.Equal(id, issuedTicket.Id);

        return issuedTicket;
    }

    private HttpClient CreateClient(string? token = null)
    {
        var client = factory.CreateClient();

        if (!string.IsNullOrWhiteSpace(token))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                token
            );
        }

        return client;
    }

    public static TheoryData<string, string, HttpStatusCode> GetTicketBoundaryCases()
    {
        return new TheoryData<string, string, HttpStatusCode>
        {
            { new string('A', 120), new string('A', 10), HttpStatusCode.Created },
            { new string('A', 121), new string('A', 10), HttpStatusCode.BadRequest },
            { new string('A', 10), new string('A', 2000), HttpStatusCode.Created },
            { new string('A', 10), new string('A', 2001), HttpStatusCode.BadRequest },
        };
    }

    public static TheoryData<string?, HttpStatusCode> GetResultBoundaryCases()
    {
        return new TheoryData<string?, HttpStatusCode>
        {
            { null, HttpStatusCode.BadRequest },
            { "", HttpStatusCode.BadRequest },
            { "   ", HttpStatusCode.BadRequest },
            { "a", HttpStatusCode.OK },
            { new string('a', 2000), HttpStatusCode.OK },
            { new string('b', 2001), HttpStatusCode.BadRequest },
        };
    }
}
