using NovaBank.Application.Accounts;
using NovaBank.Application.Customers;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Common;

// Kimin hangi kayda erişebileceği. Personel her şeye erişir; müşteri yalnız kendi kaydına ve hesaplarına.
// Başkasının kaydı 403 yerine 404 ile reddedilir: müşteri, başka bir kaydın var olduğunu öğrenemez.
public sealed class AccessPolicy(ICurrentUser currentUser)
{
    public void EnsureCanAccessCustomer(Guid customerId)
    {
        if (!currentUser.IsStaff && currentUser.CustomerId != customerId)
        {
            throw CustomerErrors.NotFound();
        }
    }

    public void EnsureCanAccessAccount(Account account)
    {
        if (!currentUser.IsStaff && currentUser.CustomerId != account.CustomerId)
        {
            throw AccountErrors.NotFound();
        }
    }
}
