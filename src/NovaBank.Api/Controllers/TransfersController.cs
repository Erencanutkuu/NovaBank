using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NovaBank.Api.Contracts.Responses;
using NovaBank.Api.Http;
using NovaBank.Application.Transactions;
using NovaBank.Application.Transfers;

namespace NovaBank.Api.Controllers;

[Route("api/accounts/{accountId:guid}/transfers")]
public sealed class TransfersController(
    TransferService transfers,
    IValidator<TransferRequest> validator) : ApiControllerBase
{
    // Cevap gönderen hesabın hareketidir.
    [HttpPost]
    [ProducesResponseType<ApiResponse<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        Guid accountId,
        [FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKey,
        TransferRequest request,
        CancellationToken cancellationToken)
    {
        var key = IdempotencyKeyHeader.Validate(idempotencyKey);
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        return IdempotentOkResponse(
            await transfers.TransferAsync(accountId, key, request, cancellationToken), "Havale yapıldı.");
    }
}
