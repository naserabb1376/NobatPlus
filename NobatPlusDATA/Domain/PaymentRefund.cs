namespace NobatPlusDATA.Domain;

public enum BookingRefundDecision { None, Refund, Keep }
public enum BookingRefundMethod { None, Bank, Wallet }
public enum BookingRefundStatus { None, Pending, Processing, Succeeded, Failed, Cancelled }

public class PaymentRefund
{
    public long ID { get; set; }
    public long PaymentID { get; set; }
    public long BookingID { get; set; }
    public Guid RequestID { get; set; }
    public decimal Amount { get; set; }
    public BookingRefundMethod Method { get; set; }
    public BookingRefundStatus Status { get; set; }
    public string? TrackingCode { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public PaymentBooking PaymentBooking { get; set; } = null!;
    public ICollection<PaymentRefundReceipt> Receipts { get; set; } = new List<PaymentRefundReceipt>();
}

public class PaymentRefundReceipt
{
    public long PaymentRefundID { get; set; }
    public long PaymentHistoryID { get; set; }
    public decimal Amount { get; set; }
    public PaymentRefund PaymentRefund { get; set; } = null!;
    public PaymentHistory PaymentHistory { get; set; } = null!;
}

public class BookingRefundSummary
{
    public long PaymentID { get; set; }
    public long BookingID { get; set; }
    public long? RefundID { get; set; }
    public bool CanRefund { get; set; }
    public bool CanDecideRefund { get; set; }
    public bool CanChooseRefundMethod { get; set; }
    public decimal RefundableAmount { get; set; }
    public decimal RefundedAmount { get; set; }
    public decimal RefundPendingAmount { get; set; }
    public BookingRefundDecision RefundDecision { get; set; }
    public BookingRefundStatus RefundStatus { get; set; }
    public BookingRefundMethod RefundMethod { get; set; }
    public decimal WaivedAmount { get; set; }
    public DateTime? FinancialClosedAt { get; set; }
}
