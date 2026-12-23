using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;

namespace NobatPlusDATA.DataLayer.Services
{
    public class FinancialAccountRep : IFinancialAccountRep
    {
        private readonly NobatPlusContext _context;
        private readonly IBillingRep _billingRep;

        public FinancialAccountRep(NobatPlusContext context, IBillingRep billingRep)
        {
            _context = context;
            _billingRep = billingRep;
        }

        public async Task<RowResultObject<FinancialAccountReport>> GetFinancialAccountAsync(long workerId, int pageIndex = 1, int pageSize = 20, DateTime? fromDate = null, DateTime? toDate = null, string transactionType = "")
        {
            var result = new RowResultObject<FinancialAccountReport>();
            try
            {
                FinancialAccount account;
                decimal reviewHold;
                await using (var transaction = await _context.Database.BeginTransactionAsync())
                {
                    await _billingRep.AcquireLockAsync();
                    account = await GetOrCreateAccountAsync(workerId);
                    reviewHold = await SyncEarningsAsync(account);
                    await transaction.CommitAsync();
                }

                var pendingSettlementAmount = await _context.SettlementRequests
                    .Where(x => x.FinancialAccountID == account.ID && x.Status == "pending")
                    .SumAsync(x => x.Amount);

                var transactionQuery = _context.FinancialTransactions
                    .AsNoTracking()
                    .Where(x => x.FinancialAccountID == account.ID);

                if (fromDate.HasValue)
                    transactionQuery = transactionQuery.Where(x => x.TransactionDate >= fromDate.Value);
                if (toDate.HasValue)
                {
                    var inclusiveEnd = toDate.Value.Date.AddDays(1);
                    transactionQuery = transactionQuery.Where(x => x.TransactionDate < inclusiveEnd);
                }
                if (!string.IsNullOrWhiteSpace(transactionType))
                    transactionQuery = transactionQuery.Where(x => x.TransactionType == transactionType);

                var filteredRows = await transactionQuery.ToListAsync();
                var transactions = await transactionQuery
                    .OrderByDescending(x => x.TransactionDate)
                    .ThenByDescending(x => x.ID)
                    .Skip((Math.Max(pageIndex, 1) - 1) * Math.Max(pageSize, 1))
                    .Take(Math.Max(pageSize, 1))
                    .Select(x => new FinancialTransactionReport
                    {
                        Id = x.ID,
                        Amount = x.Amount,
                        TransactionType = x.TransactionType,
                        Status = x.Status,
                        TransactionDate = x.TransactionDate,
                        BookingId = x.BookingID,
                        PaymentId = x.PaymentID,
                        Description = x.Description ?? "",
                        ReferenceNumber = x.ReferenceNumber
                    })
                    .ToListAsync();

                var dailyReport = filteredRows
                    .GroupBy(x => x.TransactionDate.Date)
                    .OrderBy(x => x.Key)
                    .Select(group => new FinancialDailyReport
                    {
                        Date = group.Key,
                        Income = group.Where(x => x.TransactionType == "earning").Sum(x => x.Amount),
                        Outcome = group.Where(x =>
                            x.TransactionType == "settlement_paid" ||
                           x.TransactionType == "cancellation_reversal" || x.TransactionType == "refund_reversal").Sum(x => x.Amount),
                        Count = group.Count()
                    })
                    .ToList();

                var settlements = await _context.SettlementRequests
                    .AsNoTracking()
                    .Where(x => x.FinancialAccountID == account.ID)
                    .OrderByDescending(x => x.RequestDate)
                    .ThenByDescending(x => x.ID)
                    .Take(20)
                    .Select(x => new SettlementRequestReport
                    {
                        Id = x.ID,
                        Amount = x.Amount,
                        Status = x.Status,
                        RequestDate = x.RequestDate,
                        SettlementDate = x.SettlementDate,
                        TrackingCode = x.TrackingCode,
                        Description = x.Description ?? ""
                    })
                    .ToListAsync();

                var grossEarned = await _context.FinancialTransactions
                    .Where(x => x.FinancialAccountID == account.ID && x.TransactionType == "earning" && x.Status == "success")
                    .SumAsync(x => x.Amount);
                var cancelledEarnings = await _context.FinancialTransactions
                    .Where(x => x.FinancialAccountID == account.ID && (x.TransactionType == "cancellation_reversal" || x.TransactionType == "refund_reversal") && x.Status == "success")
                    .SumAsync(x => x.Amount);
                var totalEarned = grossEarned - cancelledEarnings;

                var totalSettled = await _context.SettlementRequests
                    .Where(x => x.FinancialAccountID == account.ID && x.Status == "paid")
                    .SumAsync(x => x.Amount);

                result.Result = new FinancialAccountReport
                {
                    AccountId = account.ID,
                    WorkerId = account.WorkerID,
                    AccountType = account.AccountType,
                    Balance = account.Balance,
                    PendingSettlementAmount = pendingSettlementAmount,
                    SettlementReviewHoldAmount = reviewHold,
                    AvailableBalance = Math.Max(0, account.Balance - pendingSettlementAmount - reviewHold),
                    TotalEarned = totalEarned,
                    TotalSettled = totalSettled,
                    FilteredIncome = filteredRows.Where(x => x.TransactionType == "earning").Sum(x => x.Amount)
                        - filteredRows.Where(x => x.TransactionType == "cancellation_reversal" || x.TransactionType == "refund_reversal").Sum(x => x.Amount),
                    FilteredOutcome = filteredRows.Where(x =>
                        x.TransactionType == "settlement_paid" ||
                        x.TransactionType == "cancellation_reversal" || x.TransactionType == "refund_reversal").Sum(x => x.Amount),
                    AverageTransactionAmount = filteredRows.Count > 0 ? filteredRows.Average(x => x.Amount) : 0,
                    FilteredTransactionCount = filteredRows.Count,
                    Iban = account.Iban,
                    BankAccountOwnerName = account.BankAccountOwnerName,
                    Transactions = transactions,
                    SettlementRequests = settlements,
                    DailyReport = dailyReport
                };
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<BitResultObject> UpdateBankInfoAsync(long workerId, string iban, string ownerName)
        {
            var result = new BitResultObject();
            try
            {
                var account = await GetOrCreateAccountAsync(workerId);
                account.Iban = iban ?? "";
                account.BankAccountOwnerName = ownerName ?? "";
                account.UpdateDate = DateTime.Now.ToShamsi();
                _context.FinancialAccounts.Update(account);
                await _context.SaveChangesAsync();
                result.ID = account.ID;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<BitResultObject> RequestSettlementAsync(long workerId, decimal amount, string description = "")
        {
            var result = new BitResultObject();
            try
            {
                if (amount <= 0)
                {
                    result.Status = false;
                    result.ErrorMessage = "مبلغ تسویه معتبر نیست";
                    return result;
                }

                await using var transaction = await _context.Database.BeginTransactionAsync();
                await _billingRep.AcquireLockAsync();
                var account = await GetOrCreateAccountAsync(workerId);
                var reviewHold = await SyncEarningsAsync(account);
                var pendingAmount = await _context.SettlementRequests
                    .Where(x => x.FinancialAccountID == account.ID && x.Status == "pending")
                    .SumAsync(x => x.Amount);

                if (amount > account.Balance - pendingAmount - reviewHold)
                {
                    await transaction.CommitAsync();
                    result.Status = false;
                    result.ErrorMessage = "مبلغ درخواستی بیشتر از موجودی قابل تسویه شماست\nلطفاً مبلغی کمتر یا مساوی با موجودی قابل تسویه خود وارد کنید.";
                    return result;
                }

                var now = DateTime.Now.ToShamsi();
                var request = new SettlementRequest
                {
                    FinancialAccountID = account.ID,
                    Amount = amount,
                    Status = "pending",
                    RequestDate = now,
                    Iban = account.Iban,
                    BankAccountOwnerName = account.BankAccountOwnerName,
                    TrackingCode = "",
                    RejectReason = "",
                    Description = description,
                    CreateDate = now,
                    UpdateDate = now
                };

                await _context.SettlementRequests.AddAsync(request);
                await _context.SaveChangesAsync();

                await _context.FinancialTransactions.AddAsync(new FinancialTransaction
                {
                    FinancialAccountID = account.ID,
                    SettlementRequestID = request.ID,
                    Amount = amount,
                    TransactionType = "settlement_request",
                    Status = "pending",
                    TransactionDate = now,
                    ReferenceNumber = Guid.NewGuid().ToString("N"),
                    Description = description,
                    CreateDate = now,
                    UpdateDate = now
                });
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                result.ID = request.ID;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<ListResultObject<AdminSettlementRequestReport>> GetSettlementRequestsAsync(string status = "", int pageIndex = 1, int pageSize = 20, string searchText = "", string accountType = "", DateTime? fromDate = null, DateTime? toDate = null, string sortQuery = "")
        {
            var result = new ListResultObject<AdminSettlementRequestReport>();
            try
            {
                var query = _context.SettlementRequests
                    .Include(x => x.FinancialAccount).ThenInclude(x => x.Worker).ThenInclude(x => x.Person)
                    .AsNoTracking()
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(status))
                {
                    query = query.Where(x => x.Status == status);
                }

                if (!string.IsNullOrWhiteSpace(accountType))
                {
                    query = query.Where(x => x.FinancialAccount.AccountType == accountType);
                }

                if (fromDate.HasValue)
                {
                    query = query.Where(x => x.RequestDate >= fromDate.Value);
                }

                if (toDate.HasValue)
                {
                    var inclusiveEnd = toDate.Value.Date.AddDays(1).AddTicks(-1);
                    query = query.Where(x => x.RequestDate <= inclusiveEnd);
                }

                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    query = query.Where(x =>
                        x.FinancialAccount.Worker.WorkerName.Contains(searchText) ||
                        x.FinancialAccount.Worker.Person.FirstName.Contains(searchText) ||
                        x.FinancialAccount.Worker.Person.LastName.Contains(searchText) ||
                        x.FinancialAccount.Worker.Person.PhoneNumber.Contains(searchText) ||
                        x.Iban.Contains(searchText) ||
                        x.BankAccountOwnerName.Contains(searchText) ||
                        x.TrackingCode.Contains(searchText) ||
                        x.RejectReason.Contains(searchText) ||
                        x.Description.Contains(searchText) ||
                        x.Amount.ToString().Contains(searchText));
                }

                result.TotalCount = await query.CountAsync();
                result.PageCount = DbTools.GetPageCount(result.TotalCount, pageSize);
                result.Results = await query
                    .OrderByDescending(x => x.RequestDate)
                    .SortBy(sortQuery)
                    .Skip((Math.Max(pageIndex, 1) - 1) * Math.Max(pageSize, 1))
                    .Take(Math.Max(pageSize, 1))
                    .Select(x => new AdminSettlementRequestReport
                    {
                        Id = x.ID,
                        FinancialAccountId = x.FinancialAccountID,
                        WorkerId = x.FinancialAccount.WorkerID,
                        AccountType = x.FinancialAccount.AccountType,
                        WorkerName = x.FinancialAccount.Worker.WorkerName,
                        PersonFullName = x.FinancialAccount.Worker.Person.FirstName + " " + x.FinancialAccount.Worker.Person.LastName,
                        Amount = x.Amount,
                        Status = x.Status,
                        RequestDate = x.RequestDate,
                        SettlementDate = x.SettlementDate,
                        TrackingCode = x.TrackingCode,
                        Iban = x.Iban,
                        BankAccountOwnerName = x.BankAccountOwnerName,
                        RejectReason = x.RejectReason,
                        Description = x.Description ?? ""
                    })
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<BitResultObject> UpdateSettlementStatusAsync(long settlementRequestId, string status, string trackingCode = "", string rejectReason = "")
        {
            var result = new BitResultObject();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _billingRep.AcquireLockAsync();
                var request = await _context.SettlementRequests
                    .Include(x => x.FinancialAccount)
                    .FirstOrDefaultAsync(x => x.ID == settlementRequestId);

                if (request == null)
                {
                    result.Status = false;
                    result.ErrorMessage = "درخواست تسویه یافت نشد";
                    return result;
                }

                if (request.Status == "paid" || request.Status == "rejected")
                {
                    result.Status = false;
                    result.ErrorMessage = "وضعیت این درخواست قبلاً نهایی شده است";
                    return result;
                }

                var normalizedStatus = (status ?? "").Trim().ToLower();
                if (normalizedStatus != "paid" && normalizedStatus != "rejected")
                {
                    result.Status = false;
                    result.ErrorMessage = "وضعیت تسویه معتبر نیست";
                    return result;
                }

                if (normalizedStatus == "paid")
                {
                    var reviewHold = await SyncEarningsAsync(request.FinancialAccount);
                    if (request.FinancialAccount.Balance - reviewHold < request.Amount)
                    {
                        await transaction.CommitAsync();
                        result.Status = false;
                        result.ErrorMessage = "موجودی حساب مالی برای پرداخت این تسویه کافی نیست";
                        return result;
                    }
                }

                var now = DateTime.Now.ToShamsi();
                request.Status = normalizedStatus;
                request.TrackingCode = trackingCode ?? "";
                request.RejectReason = rejectReason ?? "";
                request.SettlementDate = normalizedStatus == "paid" ? now : null;
                request.UpdateDate = now;

                if (normalizedStatus == "paid")
                {
                    var settlementPaidExists = await _context.FinancialTransactions
                        .AnyAsync(x => x.SettlementRequestID == request.ID && x.TransactionType == "settlement_paid");

                    if (settlementPaidExists)
                    {
                        result.Status = false;
                        result.ErrorMessage = "برای این درخواست قبلاً تراکنش پرداخت تسویه ثبت شده است";
                        return result;
                    }

                    request.FinancialAccount.Balance -= request.Amount;
                    request.FinancialAccount.UpdateDate = now;
                    _context.FinancialAccounts.Update(request.FinancialAccount);

                    await _context.FinancialTransactions.AddAsync(new FinancialTransaction
                    {
                        FinancialAccountID = request.FinancialAccountID,
                        SettlementRequestID = request.ID,
                        Amount = request.Amount,
                        TransactionType = "settlement_paid",
                        Status = "paid",
                        TransactionDate = now,
                        ReferenceNumber = string.IsNullOrWhiteSpace(trackingCode) ? Guid.NewGuid().ToString("N") : trackingCode,
                        Description = "پرداخت تسویه",
                        CreateDate = now,
                        UpdateDate = now
                    });
                }

                _context.SettlementRequests.Update(request);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = request.ID;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        private async Task<FinancialAccount> GetOrCreateAccountAsync(long workerId)
        {
            var account = await _context.FinancialAccounts.FirstOrDefaultAsync(x => x.WorkerID == workerId);
            if (account != null)
            {
                return account;
            }

            var worker = await _context.Workers.AsNoTracking().FirstOrDefaultAsync(x => x.ID == workerId);
            account = new FinancialAccount
            {
                WorkerID = workerId,
                AccountType = worker?.IsWorkShop == true ? "workshop" : "worker",
                Balance = 0,
                Iban = "",
                BankAccountOwnerName = "",
                IsActive = true,
                CreateDate = DateTime.Now.ToShamsi(),
                UpdateDate = DateTime.Now.ToShamsi()
            };

            await _context.FinancialAccounts.AddAsync(account);
            await _context.SaveChangesAsync();
            return account;
        }

        private async Task<decimal> SyncEarningsAsync(FinancialAccount account)
        {
            var accountWorker = await _context.Workers.AsNoTracking().FirstOrDefaultAsync(x => x.ID == account.WorkerID);
            if (accountWorker == null)
            {
                return 0m;
            }

            var businessId = accountWorker.WorkerParentID > 0 ? accountWorker.WorkerParentID : accountWorker.ID;
            var businessSetting = await _context.BusinessBillingSettings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.BusinessID == businessId && x.IsActive);
            var workerSettings = await _context.WorkerBillingSettings.AsNoTracking()
                .Where(x => x.BusinessID == businessId)
                .ToDictionaryAsync(x => x.WorkerID);
            var workerIds = account.AccountType == "workshop"
                ? await _context.Workers.AsNoTracking()
                    .Where(x => x.ID == account.WorkerID || x.WorkerParentID == account.WorkerID)
                    .Select(x => x.ID).ToListAsync()
                : new List<long> { account.WorkerID };

            // Existing credited earnings remain on hold until a final refund or keep decision.
            var held = await _context.FinancialTransactions.AsNoTracking()
                .Where(x => x.FinancialAccountID == account.ID && x.Status == "success" && x.TransactionType == "earning" &&
                    x.PaymentID.HasValue && _context.PaymentBookings.Any(link => link.PaymentID == x.PaymentID &&
                        link.Payment.PaymentStatus != "refunded" &&
                        (x.BookingID == null || link.BookingID == x.BookingID) &&
                        link.RefundDecision != BookingRefundDecision.Keep &&
                        (link.Booking.IsCancelled || link.Booking.Status == "2" || link.Booking.Status == "3")))
                .SumAsync(x => x.Amount);
            var payments = await _context.Payments
                .Include(x => x.PaymentDetails)
                .Include(x => x.PaymentBookings).ThenInclude(x => x.Booking)
                .AsNoTracking()
                .AsSplitQuery()
                .Where(x => x.Purpose == PaymentPurposes.Service && x.PaymentStatus != "refunded")
                .Where(x => x.PaymentBookings.Any(pb => workerIds.Contains(pb.Booking.WorkerID) &&
                    (pb.RefundDecision == BookingRefundDecision.Keep ||
                     (!pb.Booking.IsCancelled && pb.Booking.Status != "2" && pb.Booking.Status != "3"))))
                .ToListAsync();
            if (payments.Count == 0) return Math.Max(0, held);

            var paymentIds = payments.Select(x => x.ID).ToList();
            var gatewayReceipts = await _context.PaymentHistories.AsNoTracking()
                .Where(x => paymentIds.Contains(x.PaymentID) && x.PaymentStatus &&
                    x.GatewayRequestState == "verified" && x.TransactionCode != null && x.TransactionCode != "")
                .GroupBy(x => x.PaymentID)
                .Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.PaymentId, x => x.Amount);
            var walletReceipts = await _context.WalletTransactions.AsNoTracking()
                .Where(x => x.PaymentID.HasValue && paymentIds.Contains(x.PaymentID.Value) && x.Status == "success" &&
                    (x.TransactionType == "payment" || x.TransactionType == "refund"))
                .GroupBy(x => x.PaymentID!.Value)
                .Select(g => new { PaymentId = g.Key, Amount = g.Sum(x => x.TransactionType == "refund" ? -x.Amount : x.Amount) })
                .ToDictionaryAsync(x => x.PaymentId, x => x.Amount);

            var earnings = (await _context.FinancialTransactions.AsNoTracking()
                .Where(x => x.FinancialAccountID == account.ID && x.TransactionType == "earning" && x.Status == "success" &&
                    x.PaymentID.HasValue && paymentIds.Contains(x.PaymentID.Value))
                .ToListAsync()).ToLookup(x => x.PaymentID!.Value);
            var now = DateTime.Now.ToShamsi();
            var newTransactions = new List<FinancialTransaction>();
            var destination = businessSetting?.SettlementDestination ?? "Business";
            var reviewHold = Math.Max(0, held);

            foreach (var payment in payments)
            {
                var history = earnings[payment.ID].ToList();
                var legacy = history.Where(x => x.Description == "booking earning" || x.Description == "shared booking earning").ToList();
                var received = gatewayReceipts.GetValueOrDefault(payment.ID) + Math.Max(0, walletReceipts.GetValueOrDefault(payment.ID));
                // The first service charge includes VAT. RemainAmount is an invoice balance, not proof of receipt.
                var serviceAmount = Math.Max(0, payment.WorkerAmount);
                var collectedForService = Math.Clamp(received - Math.Max(0, payment.VatAmount) - Math.Max(0, payment.PlarformAmount), 0, serviceAmount);
                var collectedFraction = serviceAmount > 0 ? collectedForService / serviceAmount : 0m;

                void RecordDifference(long? bookingId, decimal target, decimal booked)
                {
                    var delta = decimal.Round(target, 2, MidpointRounding.ToZero) - booked;
                    if (delta == 0) return;
                    newTransactions.Add(new FinancialTransaction
                    {
                        FinancialAccountID = account.ID,
                        BookingID = bookingId,
                        PaymentID = payment.ID,
                        Amount = delta,
                        TransactionType = "earning",
                        Status = "success",
                        TransactionDate = now,
                        ReferenceNumber = Guid.NewGuid().ToString("N"),
                        Description = delta < 0 ? "booking collection adjustment" : "booking collection earning",
                        CreateDate = now,
                        UpdateDate = now
                    });
                }

                if (legacy.Count > 0)
                {
                    // The old entry already captures the account's historical share of the whole payment.
                    // A legacy aggregate spanning a cancelled booking must be reviewed separately.
                    if (payment.PaymentBookings.Any(x => x.RefundDecision != BookingRefundDecision.Keep &&
                        (x.Booking.IsCancelled || x.Booking.Status == "2" || x.Booking.Status == "3")))
                    {
                        var activeBookingIds = payment.PaymentBookings.Where(x => !x.Booking.IsCancelled && x.Booking.Status != "2" && x.Booking.Status != "3")
                            .Select(x => x.BookingID).ToHashSet();
                        reviewHold += Math.Max(0, history.Where(x => !x.BookingID.HasValue || activeBookingIds.Contains(x.BookingID.Value))
                            .Sum(x => x.Amount));
                        continue;
                    }
                    var entitlement = legacy.GroupBy(x => x.BookingID).Sum(g => g.Max(x => x.Amount));
                    RecordDifference(legacy[0].BookingID, entitlement * collectedFraction, history.Sum(x => x.Amount));
                    continue;
                }

                foreach (var link in payment.PaymentBookings.Where(x => workerIds.Contains(x.Booking.WorkerID) &&
                    (x.RefundDecision == BookingRefundDecision.Keep || (!x.Booking.IsCancelled && x.Booking.Status is not ("2" or "3")))))
                {
                    var workerId = link.Booking.WorkerID;
                    var hasDetails = payment.PaymentDetails.Count > 0;
                    if (!hasDetails && payment.PaymentBookings.Count != 1) continue;

                    var net = hasDetails
                        ? payment.PaymentDetails.Where(x => x.BookingID == link.BookingID && x.WorkerID == workerId)
                            .Sum(x => Math.Max(0, x.WorkerServiceAmount - x.DiscountAmount))
                        : serviceAmount;

                    var businessShare = workerSettings.TryGetValue(workerId, out var setting)
                        ? Math.Clamp(setting.RevenueSharePercent, 0m, 100m) / 100m : 0m;
                    var share = accountWorker.ID == workerId && (accountWorker.IsWorkShop || accountWorker.WorkerParentID == 0) ? 1m
                        : accountWorker.IsWorkShop ? (destination == "Separate" ? businessShare : 1m)
                        : destination == "Separate" ? 1m - businessShare : 0m;

                    RecordDifference(link.BookingID, net * share * collectedFraction,
                        history.Where(x => x.BookingID == link.BookingID).Sum(x => x.Amount));
                }
            }

            if (!newTransactions.Any())
            {
                return reviewHold;
            }

            await _context.FinancialTransactions.AddRangeAsync(newTransactions);
            account.Balance += newTransactions.Sum(x => x.Amount);
            account.UpdateDate = now;
            _context.FinancialAccounts.Update(account);
            await _context.SaveChangesAsync();
            return reviewHold;
        }
    }
}
