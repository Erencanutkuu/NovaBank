namespace NovaBank.Application.Customers;

// Sayfalı müşteri listesi ve isteğe bağlı ad/soyad/e-posta araması.
public sealed record ListCustomersRequest(int Page = 1, int PageSize = 20, string? Q = null)
{
    public int GetSkip() => (Page - 1) * PageSize;

    public string? NormalizedQuery() => string.IsNullOrWhiteSpace(Q) ? null : Q.Trim();
}
