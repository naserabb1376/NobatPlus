using System.Linq.Expressions;

namespace NobatPlusDATA.Domain;

public enum PaymentStatusLevel
{
    Unknown = -1,
    Empty = 0,
    Pending = 1,
    Paid = 2,
    PartiallyPaid = 3,
    Failed = 4,
    Refunded = 5,
    Cancelled = 7
}

public static class PaymentStatusLevels
{
    // Older wallet receipts stored the method in the status field.
    private static readonly Expression<Func<Payment, string>> StoredStatus = payment =>
        (payment.PaymentStatus ?? "").Trim().ToLower() == "wallet"
            ? (payment.PaymentFinished || payment.RemainAmount <= 0 ? "paid"
                : payment.PayedAmount > 0 ? "partially_paid" : "pending")
            : (payment.PaymentStatus ?? "").Trim() == "" ? "0" : payment.PaymentStatus.Trim().ToLower();

    private static readonly Func<Payment, string> ReadStoredStatus = StoredStatus.Compile();

    public static string? ForRead(Payment payment) => ToStatus(FromStatus(ReadStoredStatus(payment)));

    public static Expression<Func<Payment, bool>> Filter(PaymentStatusLevel level)
    {
        var status = ToStatus(level);
        Expression body = status != null
            ? Expression.Equal(StoredStatus.Body, Expression.Constant(status))
            : Expression.Not(Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { typeof(string) },
                Expression.Constant(Enum.GetValues<PaymentStatusLevel>().Select(ToStatus).OfType<string>().ToArray()),
                StoredStatus.Body));
        return Expression.Lambda<Func<Payment, bool>>(body, StoredStatus.Parameters);
    }

    public static string? ToStatus(PaymentStatusLevel level) => level switch
    {
        PaymentStatusLevel.Empty => "0",
        PaymentStatusLevel.Pending => "pending",
        PaymentStatusLevel.Paid => "paid",
        PaymentStatusLevel.PartiallyPaid => "partially_paid",
        PaymentStatusLevel.Failed => "failed",
        PaymentStatusLevel.Refunded => "refunded",
        PaymentStatusLevel.Cancelled => "cancelled",
        _ => null
    };

    public static PaymentStatusLevel FromStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        null or "" or "0" => PaymentStatusLevel.Empty,
        "pending" => PaymentStatusLevel.Pending,
        "paid" => PaymentStatusLevel.Paid,
        "partially_paid" => PaymentStatusLevel.PartiallyPaid,
        "failed" => PaymentStatusLevel.Failed,
        "refunded" => PaymentStatusLevel.Refunded,
        "cancelled" => PaymentStatusLevel.Cancelled,
        _ => PaymentStatusLevel.Unknown
    };
}
