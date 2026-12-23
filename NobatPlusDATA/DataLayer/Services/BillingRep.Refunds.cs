using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;

namespace NobatPlusDATA.DataLayer.Services;

public partial class BillingRep
{
    private static bool IsFinalBooking(Booking booking) => booking.IsCancelled || booking.Status is "2" or "3";

    private Task<bool> HasBlockedBookingPaymentAsync(long paymentId) => _context.PaymentBookings.AnyAsync(x =>
        x.PaymentID == paymentId && (x.FinancialClosedAt != null || x.Booking.IsCancelled ||
        x.Booking.Status == "2" || x.Booking.Status == "3" || x.Booking.Status == "5"));

    private IQueryable<PaymentHistory> SuccessfulReceipts(long paymentId) =>
        _context.PaymentHistories.Where(x => x.PaymentID == paymentId && x.PaymentStatus && x.Amount > 0);

    private static bool IsRefundableReceipt(PaymentHistory receipt) =>
        receipt.GetDisplayPaymentMethod() == PaymentMethod.Wallet ||
        (receipt.GetDisplayPaymentMethod() == PaymentMethod.Gateway &&
         receipt.GatewayRequestState == "verified" && !string.IsNullOrWhiteSpace(receipt.TransactionCode));

    public Task<BitResultObject> CloseUnpaidBookingAsync(long bookingId) => WriteAsync(async () =>
    {
        var links = await _context.PaymentBookings.Where(x => x.BookingID == bookingId && x.Payment.Purpose == PaymentPurposes.Service)
            .Include(x => x.Booking)
            .Include(x => x.Payment).ThenInclude(x => x.PaymentBookings).ThenInclude(x => x.Booking)
            .Include(x => x.Payment).ThenInclude(x => x.PaymentDetails)
            .ToListAsync();
        foreach (var link in links.Where(x => IsFinalBooking(x.Booking) && x.FinancialClosedAt == null))
        {
            var payment = link.Payment;
            if (await HasUnresolvedGatewayAttemptAsync(payment.ID))
                throw new InvalidOperationException("ابتدا باید نتیجه درخواست درگاه برای این نوبت مشخص شود");
            if (payment.PayedAmount > 0 || payment.PaymentStatus == "refunded" || await SuccessfulReceipts(payment.ID).AnyAsync())
                continue;
            if (payment.PaymentBookings.Any(x => !IsFinalBooking(x.Booking))) continue;

            var now = DateTime.UtcNow;
            var shares = payment.PaymentBookings.OrderBy(x => x.BookingID).ToList();
            var amounts = shares.Select(x => payment.PaymentDetails
                .Where(d => d.BookingID == x.BookingID).Sum(d => Math.Max(0, d.WorkerServiceAmount - d.DiscountAmount))).ToArray();
            var total = amounts.Sum();
            if (shares.Count > 1 && total <= 0 && payment.AllPaymentAmount > 0) continue;

            var unallocated = payment.AllPaymentAmount;
            for (var i = 0; i < shares.Count; i++)
            {
                var waived = i == shares.Count - 1 ? unallocated :
                    total == 0 ? 0 : decimal.Round(payment.AllPaymentAmount * amounts[i] / total, 2, MidpointRounding.ToZero);
                shares[i].WaivedAmount = waived;
                shares[i].FinancialClosedAt = now;
                unallocated -= waived;
            }
            ClosePayment(payment, PaymentStatusLevel.Cancelled, now);
        }
        return bookingId;
    });

    private Task<bool> HasUnresolvedGatewayAttemptAsync(long paymentId) =>
        _context.PaymentHistories.AnyAsync(x => x.PaymentID == paymentId && !x.PaymentStatus &&
            (x.GatewayRequestState == "creating" || x.GatewayRequestState == "requested"));

    private static void ClosePayment(Payment payment, PaymentStatusLevel status, DateTime now)
    {
        payment.RemainAmount = 0;
        // PaymentFinished represents a fully received invoice, not just a closed balance.
        payment.PaymentFinished = status == PaymentStatusLevel.Paid;
        payment.SetFinancialStatus(status);
        payment.UpdateDate = now;
    }

    public Task<BitResultObject> SetBookingRefundDecisionAsync(long bookingId, long paymentId, BookingRefundDecision decision,
        Guid requestId, string? reason, long personId, bool isAdmin, PaymentProviderScope? provider) => WriteAsync(async () =>
    {
        if (personId <= 0 || requestId == Guid.Empty || decision is not (BookingRefundDecision.Refund or BookingRefundDecision.Keep))
            throw new InvalidOperationException("تصمیم و شناسه درخواست معتبر الزامی است");
        var link = await _context.PaymentBookings.Include(x => x.Booking).Include(x => x.Payment).Include(x => x.Refund)
            .SingleOrDefaultAsync(x => x.PaymentID == paymentId && x.BookingID == bookingId && x.Payment.Purpose == PaymentPurposes.Service)
            ?? throw new InvalidOperationException("پرداخت مرتبط با نوبت یافت نشد");
        if (!isAdmin && (provider == null || provider.PersonId != personId ||
            !await ManagedPaymentWorkers(_context, provider).ContainsAsync(link.Booking.WorkerID)))
            throw new InvalidOperationException("ثبت تصمیم مالی این نوبت مجاز نیست");
        if (link.RefundDecisionRequestID == requestId && link.RefundDecision == decision &&
            link.RefundDecisionByPersonID == personId && link.RefundReason == reason?.Trim())
            return link.Refund?.ID ?? 0;
        if (link.RefundDecision != BookingRefundDecision.None || link.FinancialClosedAt.HasValue || !IsFinalBooking(link.Booking))
            throw new InvalidOperationException("نوبت باید نهایی شده و هنوز بدون تصمیم مالی باشد");
        if (await _context.PaymentBookings.CountAsync(x => x.PaymentID == paymentId) != 1)
            throw new InvalidOperationException("این پرداخت مشترک است و سهم دریافت هر نوبت مشخص نیست");
        if (await HasUnresolvedGatewayAttemptAsync(paymentId))
            throw new InvalidOperationException("ابتدا نتیجه درخواست درگاه باید مشخص شود");
        if (link.Payment.PaymentStatus == "refunded" || await _context.WalletTransactions.AnyAsync(x =>
            x.PaymentID == paymentId && x.TransactionType == "refund" && x.Status == "success"))
            throw new InvalidOperationException("این پرداخت قبلاً استرداد شده یا نیازمند بررسی سابقه است");
        if (await _context.PaymentBookings.AnyAsync(x => x.RefundDecisionRequestID == requestId))
            throw new InvalidOperationException("شناسه درخواست قبلاً برای تصمیم دیگری استفاده شده است");

        var receipts = await SuccessfulReceipts(paymentId).ToListAsync();
        var received = receipts.Sum(x => x.Amount);
        if (received <= 0 || received != link.Payment.PayedAmount || received > link.Payment.AllPaymentAmount)
            throw new InvalidOperationException("مبلغ دریافت‌شده با سوابق پرداخت تطابق ندارد");
        if (decision == BookingRefundDecision.Refund && receipts.Any(x => !IsRefundableReceipt(x)))
            throw new InvalidOperationException("استرداد سیستمی برای دریافت حضوری یا رسید بدون تأیید فعال نیست");

        var now = DateTime.UtcNow;
        link.RefundDecision = decision;
        link.RefundDecisionDate = now;
        link.RefundDecisionByPersonID = personId;
        link.RefundDecisionRequestID = requestId;
        link.RefundReason = reason?.Trim();
        link.WaivedAmount = link.Payment.AllPaymentAmount - received;
        link.FinancialClosedAt = now;
        ClosePayment(link.Payment, received == link.Payment.AllPaymentAmount ? PaymentStatusLevel.Paid : PaymentStatusLevel.PartiallyPaid, now);
        if (decision == BookingRefundDecision.Keep) return 0;

        var refund = new PaymentRefund
        {
            PaymentBooking = link, RequestID = requestId, Amount = received,
            Status = BookingRefundStatus.Pending, CreateDate = now,
            Receipts = receipts.Select(x => new PaymentRefundReceipt { PaymentHistoryID = x.ID, Amount = x.Amount }).ToList()
        };
        _context.PaymentRefunds.Add(refund);
        await _context.SaveChangesAsync();
        return refund.ID;
    });

    public Task<BitResultObject> ChooseBookingRefundMethodAsync(long refundId, BookingRefundMethod method, long personId) => WriteAsync(async () =>
    {
        var refund = await _context.PaymentRefunds.Include(x => x.PaymentBooking).ThenInclude(x => x.Booking).ThenInclude(x => x.Customer)
            .Include(x => x.PaymentBooking).ThenInclude(x => x.Payment)
            .SingleOrDefaultAsync(x => x.ID == refundId && x.PaymentBooking.Booking.Customer.PersonID == personId && personId > 0)
            ?? throw new InvalidOperationException("درخواست استرداد برای این مشتری یافت نشد");
        if (refund.Status == BookingRefundStatus.Succeeded && refund.Method == method) return refund.ID;
        if (method != BookingRefundMethod.Wallet || refund.Status != BookingRefundStatus.Pending)
            throw new InvalidOperationException("در این مرحله فقط استرداد به کیف پول برای درخواست در انتظار فعال است");
        var link = refund.PaymentBooking;
        if (!IsFinalBooking(link.Booking) || link.RefundDecision != BookingRefundDecision.Refund || !link.FinancialClosedAt.HasValue)
            throw new InvalidOperationException("وضعیت نوبت برای استرداد معتبر نیست");

        var earnings = await _context.FinancialTransactions.Include(x => x.FinancialAccount)
            .Where(x => x.PaymentID == refund.PaymentID && (x.BookingID == refund.BookingID || x.BookingID == null) &&
                x.Status == "success" && (x.TransactionType == "earning" || x.TransactionType == "cancellation_reversal"))
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var group in earnings.GroupBy(x => x.FinancialAccountID))
        {
            var amount = group.Sum(x => x.TransactionType == "earning" ? x.Amount : -x.Amount);
            if (amount <= 0) continue;
            var account = group.First().FinancialAccount;
            var reserved = await _context.SettlementRequests.Where(x => x.FinancialAccountID == account.ID && x.Status == "pending")
                .SumAsync(x => x.Amount);
            if (amount > account.Balance - reserved)
                throw new InvalidOperationException("وجه تسویه یا رزرو شده است؛ استرداد نیازمند بررسی مالی است");
            account.Balance -= amount;
            account.UpdateDate = now;
            _context.FinancialTransactions.Add(new FinancialTransaction
            {
                FinancialAccountID = group.Key, PaymentRefundID = refund.ID, PaymentID = refund.PaymentID, BookingID = refund.BookingID,
                Amount = amount, TransactionType = "refund_reversal", Status = "success", ReferenceNumber = $"refund:{refund.ID}",
                TransactionDate = now, CreateDate = now, UpdateDate = now
            });
        }

        var wallet = await WalletRep.GetOrCreateWalletAsync(_context, link.Booking.CustomerID);
        if (!wallet.IsActive) throw new InvalidOperationException("کیف پول مشتری فعال نیست");
        wallet.Balance += refund.Amount;
        wallet.UpdateDate = now;
        refund.Method = method;
        refund.Status = BookingRefundStatus.Succeeded;
        refund.CompletedAt = now;
        refund.TrackingCode = $"payment-refund:{refund.ID}";
        _context.WalletTransactions.Add(new WalletTransaction
        {
            WalletID = wallet.ID, PaymentID = refund.PaymentID, BookingID = refund.BookingID, PaymentRefundID = refund.ID,
            Amount = refund.Amount, TransactionType = "refund", Status = "success", ReferenceNumber = refund.TrackingCode,
            TransactionDate = now, CreateDate = now, UpdateDate = now
        });
        ClosePayment(link.Payment, PaymentStatusLevel.Refunded, now);
        return refund.ID;
    });

    public async Task<List<BookingRefundSummary>> GetBookingRefundSummariesAsync(long[] bookingIds, long paymentId,
        long personId, bool isAdmin, PaymentProviderScope? provider)
    {
        var managed = provider != null && provider.PersonId == personId
            ? await ManagedPaymentWorkers(_context, provider).ToArrayAsync() : Array.Empty<long>();
        var links = await _context.PaymentBookings.AsNoTracking().Where(x => bookingIds.Contains(x.BookingID) &&
                (paymentId <= 0 || x.PaymentID == paymentId) && x.Payment.Purpose == PaymentPurposes.Service &&
                (isAdmin || managed.Contains(x.Booking.WorkerID) || x.Booking.Customer.PersonID == personId))
            .Include(x => x.Booking).ThenInclude(x => x.Customer).Include(x => x.Payment).Include(x => x.Refund).ToListAsync();
        var ids = links.Select(x => x.PaymentID).Distinct().ToArray();
        if (ids.Length == 0) return new();
        var shared = await _context.PaymentBookings.Where(x => ids.Contains(x.PaymentID)).GroupBy(x => x.PaymentID)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToListAsync();
        var histories = (await _context.PaymentHistories.AsNoTracking().Where(x => ids.Contains(x.PaymentID)).ToListAsync())
            .ToLookup(x => x.PaymentID);
        var legacyRefunds = await _context.WalletTransactions.AsNoTracking().Where(x => x.PaymentID.HasValue && ids.Contains(x.PaymentID.Value) &&
                x.PaymentRefundID == null && x.TransactionType == "refund" && x.Status == "success")
            .GroupBy(x => new { x.PaymentID, x.BookingID }).Select(g => new { g.Key.PaymentID, g.Key.BookingID, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => (x.PaymentID, x.BookingID), x => x.Amount);
        return links.Select(link =>
        {
            var refund = link.Refund;
            var receipts = histories[link.PaymentID].Where(x => x.PaymentStatus && x.Amount > 0).ToArray();
            var received = receipts.Sum(x => x.Amount);
            var legacy = legacyRefunds.GetValueOrDefault(((long?)link.PaymentID, (long?)link.BookingID));
            var canDecide = IsFinalBooking(link.Booking) && link.FinancialClosedAt == null && !shared.Contains(link.PaymentID) &&
                received > 0 && received == link.Payment.PayedAmount && received <= link.Payment.AllPaymentAmount &&
                legacy == 0 && link.Payment.PaymentStatus != "refunded" &&
                !histories[link.PaymentID].Any(x => !x.PaymentStatus && x.GatewayRequestState is "creating" or "requested");
            var eligible = canDecide && receipts.All(IsRefundableReceipt);
            var decisionAccess = isAdmin || managed.Contains(link.Booking.WorkerID);
            return new BookingRefundSummary
            {
                PaymentID = link.PaymentID, BookingID = link.BookingID, RefundID = refund?.ID,
                CanRefund = eligible && decisionAccess,
                CanDecideRefund = canDecide && decisionAccess,
                CanChooseRefundMethod = refund?.Status == BookingRefundStatus.Pending && link.Booking.Customer.PersonID == personId,
                RefundableAmount = eligible ? received : 0,
                RefundedAmount = refund?.Status == BookingRefundStatus.Succeeded ? refund.Amount : legacy,
                RefundPendingAmount = refund?.Status == BookingRefundStatus.Pending ? refund.Amount : 0,
                RefundDecision = link.RefundDecision,
                RefundMethod = refund?.Method ?? (legacy > 0 ? BookingRefundMethod.Wallet : BookingRefundMethod.None),
                RefundStatus = refund?.Status ?? (legacy > 0 ? BookingRefundStatus.Succeeded : BookingRefundStatus.None),
                FinancialClosedAt = link.FinancialClosedAt, WaivedAmount = link.WaivedAmount
            };
        }).ToList();
    }
}
