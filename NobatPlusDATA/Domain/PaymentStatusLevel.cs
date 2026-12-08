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
    Wallet = 6
}

public static class PaymentStatusLevels
{
    public static string? ToStatus(PaymentStatusLevel level) => level switch
    {
        PaymentStatusLevel.Empty => "0",
        PaymentStatusLevel.Pending => "pending",
        PaymentStatusLevel.Paid => "paid",
        PaymentStatusLevel.PartiallyPaid => "partially_paid",
        PaymentStatusLevel.Failed => "failed",
        PaymentStatusLevel.Refunded => "refunded",
        PaymentStatusLevel.Wallet => "wallet",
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
        "wallet" => PaymentStatusLevel.Wallet,
        _ => PaymentStatusLevel.Unknown
    };
}
