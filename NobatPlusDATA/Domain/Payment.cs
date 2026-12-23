using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domains;

namespace NobatPlusDATA.Domain
{
    public sealed record PaymentProviderScope(long PersonId, long WorkerId, bool IncludeMembers);

    public sealed record PaymentBookingCustomer(long CustomerId, long PersonId);

    public class Payment : BaseEntity
    {
        public string Purpose { get; set; } = PaymentPurposes.Service;
        public string CurrencyCode { get; set; } = "IRR";
        public long? OwnerPersonID { get; set; }
        public long DiscountID { get; set; }
        public decimal AllPaymentAmount { get; set; }
        public decimal DepositAmount { get; set; }
        public decimal PayedAmount { get; set; }
        public decimal RemainAmount { get; set; }
        public decimal TotalServiceAmount { get; set; }
        public decimal DiscountedServiceAmount { get; set; }
        public decimal WorkerAmount { get; set; }
        public decimal PlarformAmount { get; set; }
        public decimal VatAmount { get; set; }
        public DateTime PaymentDate { get; set; }
        public string PaymentStatus { get; set; }
        public bool PaymentFinished { get; set; }
        public int PaymentLevel { get; set; }

        public void SetFinancialStatus(PaymentStatusLevel status)
        {
            PaymentStatus = PaymentStatusLevels.ToStatus(status) ?? throw new ArgumentOutOfRangeException(nameof(status));
            PaymentLevel = (int)status;
        }

        public bool TryApplyInPersonReceipt(decimal confirmedAmount, decimal receiptAmount)
        {
            if (PaymentFinished || receiptAmount <= 0 || confirmedAmount < 0 ||
                receiptAmount > AllPaymentAmount - confirmedAmount)
                return false;

            PayedAmount = confirmedAmount + receiptAmount;
            RemainAmount = AllPaymentAmount - PayedAmount;
            PaymentFinished = RemainAmount == 0;
            SetFinancialStatus(PaymentFinished ? PaymentStatusLevel.Paid : PaymentStatusLevel.PartiallyPaid);
            return true;
        }

        public Discount? Discount { get; set; }
        public ICollection<PaymentBooking> PaymentBookings { get; set; }
        public ICollection<PaymentDetail> PaymentDetails { get; set; }
    }

    public class PaymentBooking
    {
        public BookingRefundDecision RefundDecision { get; set; }
        public DateTime? RefundDecisionDate { get; set; }
        public long? RefundDecisionByPersonID { get; set; }
        public Guid? RefundDecisionRequestID { get; set; }
        public string? RefundReason { get; set; }
        public decimal WaivedAmount { get; set; }
        public DateTime? FinancialClosedAt { get; set; }
        public PaymentRefund? Refund { get; set; }
        public long PaymentID { get; set; }
        public Payment Payment { get; set; }

        public long BookingID { get; set; }
        public Booking Booking { get; set; }
    }

   public class CalcPaymentDTO
    {
        public long AppliedDiscountID { get; set; }
        public decimal AllPaymentAmount { get; set; }
        public decimal DepositAmount { get; set; }
        public decimal PayedAmount { get; set; }
        public decimal RemainAmount { get; set; }
        public decimal TotalServiceAmount { get; set; }
        public decimal DiscountedServiceAmount { get; set; }
        public decimal WorkerAmount { get; set; }
        public decimal PlatformAmount { get; set; }
        public decimal VatAmount { get; set; }
        public List<WorkerServiceWithDiscountDto> workerServiceWithDiscountDtos { get; set; } = new List<WorkerServiceWithDiscountDto>();

    }
}
