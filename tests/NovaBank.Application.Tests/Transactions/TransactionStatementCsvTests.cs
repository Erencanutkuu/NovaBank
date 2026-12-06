using NovaBank.Application.Transactions;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Tests.Transactions;

public sealed class TransactionStatementCsvTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 15, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Format_IncludesUtf8BomHeaderAndSignedAmounts()
    {
        var sender = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        var receiver = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        var deposit = sender.Deposit(500m, Now)!;
        var transfer = sender.TransferTo(receiver, 125.50m, "Kira, Aralık", Now);

        var csv = TransactionStatementCsv.Format(sender, [transfer.Outgoing!, deposit]);

        Assert.StartsWith("\uFEFF", csv);
        var lines = csv.TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Equal("Tarih,İşlem,Tutar,Para Birimi,Kalan Bakiye,Karşı IBAN,Açıklama", lines[0]);
        Assert.Contains($"Giden havale,-125.50,TRY,374.50,{receiver.Iban.Value},\"Kira, Aralık\"", lines[1]);
        Assert.Contains("Para yatırma,500.00,TRY,500.00,,", lines[2]);
    }

    [Theory]
    [InlineData("=CMD|' /C calc'!A0")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1:A2)")]
    public void Format_NeutralizesCsvFormulaInjection(string dangerousDescription)
    {
        var sender = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        var receiver = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        sender.Deposit(100m, Now);
        var transfer = sender.TransferTo(receiver, 10m, dangerousDescription, Now);

        var csv = TransactionStatementCsv.Format(sender, [transfer.Outgoing!]);
        var dataLine = csv.TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries)[1];

        Assert.Contains($"'{dangerousDescription}", dataLine);
    }
}
