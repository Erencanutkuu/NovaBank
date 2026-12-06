using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaBank.Api.Auth;
using NovaBank.Api.Contracts.Responses;
using NovaBank.Api.Http;
using NovaBank.Application.Common;
using NovaBank.Application.Transactions;

namespace NovaBank.Api.Controllers;

[Route("api/accounts/{accountId:guid}")]
public sealed class TransactionsController(
    TransactionService transactions,
    IValidator<MoveMoneyRequest> moveValidator,
    IValidator<ListTransactionsRequest> listValidator) : ApiControllerBase
{
    // Para yatırma yalnız personelde (şubede nakit gibi); müşteri kendine para yaratamaz.
    [HttpPost("deposit")]
    [Authorize(Roles = AuthExtensions.StaffRole)]
    [ProducesResponseType<ApiResponse<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Deposit(
        Guid accountId,
        [FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKey,
        MoveMoneyRequest request,
        CancellationToken cancellationToken)
    {
        var key = IdempotencyKeyHeader.Validate(idempotencyKey);
        await moveValidator.ValidateAndThrowAsync(request, cancellationToken);

        return IdempotentOkResponse(await transactions.DepositAsync(accountId, key, request, cancellationToken), "Para yatırıldı.");
    }

    [HttpPost("withdraw")]
    [ProducesResponseType<ApiResponse<TransactionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Withdraw(
        Guid accountId,
        [FromHeader(Name = IdempotencyKeyHeader.Name)] string? idempotencyKey,
        MoveMoneyRequest request,
        CancellationToken cancellationToken)
    {
        var key = IdempotencyKeyHeader.Validate(idempotencyKey);
        await moveValidator.ValidateAndThrowAsync(request, cancellationToken);

        return IdempotentOkResponse(await transactions.WithdrawAsync(accountId, key, request, cancellationToken), "Para çekildi.");
    }

    [HttpGet("transactions")]
    [ProducesResponseType<ApiResponse<PagedResult<TransactionDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(
        Guid accountId, [FromQuery] ListTransactionsRequest request, CancellationToken cancellationToken)
    {
        await listValidator.ValidateAndThrowAsync(request, cancellationToken);

        return OkResponse(await transactions.ListAsync(accountId, request, cancellationToken));
    }

    [HttpGet("transactions/export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/csv")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Export(
        Guid accountId, [FromQuery] ListTransactionsRequest request, CancellationToken cancellationToken)
    {
        await listValidator.ValidateAndThrowAsync(request, cancellationToken);

        var (fileName, csv) = await transactions.ExportCsvAsync(accountId, request, cancellationToken);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", fileName);
    }
}
