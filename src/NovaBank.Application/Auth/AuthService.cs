using NovaBank.Application.Common;
using NovaBank.Application.Customers;
using NovaBank.Application.Users;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Auth;

public sealed class AuthService(
    IUserRepository users,
    ICustomerRepository customers,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ICurrentUser currentUser,
    IAuthAuditLogger audit)
{
    // appsettings.Development.json içindeki bilinen geliştirme şifresi; Development dışında kabul edilmez.
    public const string DevBootstrapPassword = "NovaBank-Dev-2026!";

    // Olmayan e-postada da bir hash doğrulanır; cevap süresi e-postanın kayıtlı olup olmadığını ele vermez.
    private static string? _dummyHash;

    private string DummyHash => _dummyHash ??= passwordHasher.Hash("NovaBank-olmayan-kullanici");

    // Müşteri kaydı ve kullanıcı birlikte oluşur: ya ikisi de yazılır ya hiçbiri.
    public async Task<MeDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = Customer.NormalizeEmail(request.Email);

        // Olağan durum burada yakalanır; aynı anda gelen istekleri veritabanındaki benzersiz index'ler yakalar.
        if (await customers.EmailExistsAsync(email, cancellationToken) || await users.EmailExistsAsync(email, cancellationToken))
        {
            throw CustomerErrors.EmailAlreadyExists();
        }

        var passwordHash = passwordHasher.Hash(request.Password); // Yavaş işlem; veritabanı işlemi açılmadan yapılır.
        var now = timeProvider.GetUtcNowInMicroseconds();

        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        var customer = Customer.Create(request.FirstName, request.LastName, email, now);
        await customers.AddAsync(customer, cancellationToken);

        var user = User.CreateCustomer(customer.Id, email, passwordHash, now);
        await users.AddAsync(user, cancellationToken);

        await work.CommitAsync(cancellationToken);

        return MeDto.From(user, customer);
    }

    public async Task<MeDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = Customer.NormalizeEmail(request.Email!);
        var password = request.Password!;
        var now = timeProvider.GetUtcNowInMicroseconds();

        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        // Satır kilitlenir: aynı anda gelen yanlış denemeler sayacı birbirinin üstüne yazamaz.
        var user = await users.FindByEmailForUpdateAsync(email, cancellationToken);

        if (user is null || user.IsLockedOut(now))
        {
            if (user is not null)
            {
                audit.LoginRejectedLockedOut(user.Id);
            }

            passwordHasher.Verify(DummyHash, password);
            throw AuthErrors.InvalidCredentials();
        }

        if (!passwordHasher.Verify(user.PasswordHash, password))
        {
            user.RecordFailedLogin(now);
            await work.CommitAsync(cancellationToken); // Hata sayısı kaydedilir, sonra reddedilir.
            audit.LoginFailed(user.Id, user.FailedLoginCount, user.IsLockedOut(now));
            throw AuthErrors.InvalidCredentials();
        }

        user.RecordSuccessfulLogin();
        await work.CommitAsync(cancellationToken);

        return await ToMeAsync(user, cancellationToken);
    }

    public async Task<MeDto> GetMeAsync(CancellationToken cancellationToken)
    {
        // Oturum geçerli ama kullanıcı silinmişse oturum yok sayılır.
        var user = await users.FindAsync(currentUser.UserId, cancellationToken) ?? throw AuthErrors.Unauthenticated();

        return await ToMeAsync(user, cancellationToken);
    }

    // Ayar verilmişse ve hiç personel yoksa ilk personeli oluşturur.
    public async Task EnsureBootstrapStaffAsync(
        string? email, string? password, bool allowDevPassword, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (!allowDevPassword && password == DevBootstrapPassword)
        {
            throw new InvalidOperationException("Bilinen geliştirme şifresi Development dışında kullanılamaz.");
        }

        if (password.Length < RegisterRequestValidator.MinPasswordLength)
        {
            throw new InvalidOperationException("Auth:BootstrapStaff:Password en az 12 karakter olmalıdır.");
        }

        if (await users.AnyStaffAsync(cancellationToken))
        {
            return;
        }

        await users.AddAsync(
            User.CreateStaff(email, passwordHasher.Hash(password), timeProvider.GetUtcNowInMicroseconds()),
            cancellationToken);
    }

    private async Task<MeDto> ToMeAsync(User user, CancellationToken cancellationToken)
    {
        var customer = user.CustomerId is { } customerId
            ? await customers.FindAsync(customerId, cancellationToken)
            : null;

        return MeDto.From(user, customer);
    }
}
