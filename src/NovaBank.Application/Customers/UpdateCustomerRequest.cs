namespace NovaBank.Application.Customers;

public sealed record UpdateCustomerRequest(string FirstName, string LastName, string Email);
