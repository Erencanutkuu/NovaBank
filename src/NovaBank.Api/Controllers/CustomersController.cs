using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NovaBank.Api.Auth;
using NovaBank.Api.Contracts.Responses;
using NovaBank.Application.Common;
using NovaBank.Application.Customers;

namespace NovaBank.Api.Controllers;

[Route("api/customers")]
public sealed class CustomersController(
    CustomerService customers,
    IValidator<CreateCustomerRequest> createValidator,
    IValidator<UpdateCustomerRequest> updateValidator,
    IValidator<ListCustomersRequest> listValidator) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Roles = AuthExtensions.StaffRole)]
    [ProducesResponseType<ApiResponse<CustomerDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var customer = await customers.CreateAsync(request, cancellationToken);

        return CreatedResponse(nameof(Get), new { id = customer.Id }, customer, "Müşteri oluşturuldu.");
    }

    // Tüm müşterilerin kişisel verisini listeler: yalnız personel.
    [HttpGet]
    [Authorize(Roles = AuthExtensions.StaffRole)]
    [ProducesResponseType<ApiResponse<PagedResult<CustomerDto>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] ListCustomersRequest request, CancellationToken cancellationToken)
    {
        await listValidator.ValidateAndThrowAsync(request, cancellationToken);

        return OkResponse(await customers.ListAsync(request, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<CustomerDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        OkResponse(await customers.GetAsync(id, cancellationToken));

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AuthExtensions.StaffRole)]
    [ProducesResponseType<ApiResponse<CustomerDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id, UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        return OkResponse(await customers.UpdateAsync(id, request, cancellationToken), "Müşteri güncellendi.");
    }
}
