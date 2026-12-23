using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;

namespace NobatPlusDATA.DataLayer.Services
{
    public class WalletRep : IWalletRep
    {
        private readonly NobatPlusContext _context;
        private readonly IPaymentRep _paymentRep;
        private readonly IBillingRep _billingRep;
        private readonly IBookingRep _bookingRep;

        public WalletRep(NobatPlusContext context, IPaymentRep paymentRep, IBillingRep billingRep, IBookingRep bookingRep)
        {
            _context = context;
            _paymentRep = paymentRep;
            _billingRep = billingRep;
            _bookingRep = bookingRep;
        }

        public async Task<RowResultObject<WalletReport>> GetWalletAsync(long customerId, int pageIndex = 1, int pageSize = 20)
        {
            var result = new RowResultObject<WalletReport>();
            try
            {
                var wallet = await _context.Wallets.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerID == customerId);
                if (wallet == null)
                {
                    await using var transaction = await _context.Database.BeginTransactionAsync();
                    await _billingRep.AcquireLockAsync();
                    wallet = await GetOrCreateWalletAsync(_context, customerId);
                    await transaction.CommitAsync();
                }
                var transactions = await _context.WalletTransactions
                    .AsNoTracking()
                    .Where(x => x.WalletID == wallet.ID)
                    .OrderByDescending(x => x.TransactionDate)
                    .ThenByDescending(x => x.ID)
                    .Skip((Math.Max(pageIndex, 1) - 1) * Math.Max(pageSize, 1))
                    .Take(Math.Max(pageSize, 1))
                    .Select(x => new WalletTransactionReport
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

                result.Result = new WalletReport
                {
                    WalletId = wallet.ID,
                    CustomerId = wallet.CustomerID,
                    Balance = wallet.Balance,
                    Transactions = transactions
                };
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<ListResultObject<AdminWalletTransactionReport>> GetWalletTransactionsAsync(int pageIndex = 1, int pageSize = 20, string searchText = "", string transactionType = "")
        {
            var result = new ListResultObject<AdminWalletTransactionReport>();
            try
            {
                var query = _context.WalletTransactions
                    .Include(x => x.Wallet).ThenInclude(x => x.Customer).ThenInclude(x => x.Person)
                    .AsNoTracking();

                if (!string.IsNullOrWhiteSpace(transactionType))
                {
                    query = query.Where(x => x.TransactionType == transactionType);
                }

                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    query = query.Where(x =>
                        x.ReferenceNumber.Contains(searchText) ||
                        x.Description.Contains(searchText) ||
                        x.Wallet.Customer.Person.FirstName.Contains(searchText) ||
                        x.Wallet.Customer.Person.LastName.Contains(searchText) ||
                        x.Wallet.Customer.Person.PhoneNumber.Contains(searchText));
                }

                result.TotalCount = await query.CountAsync();
                result.PageCount = DbTools.GetPageCount(result.TotalCount, pageSize);
                result.Results = await query
                    .OrderByDescending(x => x.TransactionDate)
                    .ThenByDescending(x => x.ID)
                    .Skip((Math.Max(pageIndex, 1) - 1) * Math.Max(pageSize, 1))
                    .Take(Math.Max(pageSize, 1))
                    .Select(x => new AdminWalletTransactionReport
                    {
                        Id = x.ID,
                        WalletId = x.WalletID,
                        CustomerId = x.Wallet.CustomerID,
                        CustomerName = x.Wallet.Customer.Person.FirstName + " " + x.Wallet.Customer.Person.LastName,
                        CustomerPhoneNumber = x.Wallet.Customer.Person.PhoneNumber,
                        WalletBalance = x.Wallet.Balance,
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
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<BitResultObject> ChargeWalletAsync(long customerId, decimal amount, string description = "")
        {
            var result = new BitResultObject();
            try
            {
                if (amount <= 0)
                {
                    result.Status = false;
                    result.ErrorMessage = "مبلغ شارژ کیف پول معتبر نیست";
                    return result;
                }

                await using var dbTransaction = await _context.Database.BeginTransactionAsync();
                await _billingRep.AcquireLockAsync();
                var wallet = await GetOrCreateWalletAsync(_context, customerId);
                wallet.Balance += amount;
                wallet.UpdateDate = DateTime.Now.ToShamsi();

                var transaction = new WalletTransaction
                {
                    WalletID = wallet.ID,
                    Amount = amount,
                    TransactionType = "charge",
                    Status = "success",
                    TransactionDate = DateTime.Now.ToShamsi(),
                    ReferenceNumber = Guid.NewGuid().ToString("N"),
                    Description = description,
                    CreateDate = DateTime.Now.ToShamsi(),
                    UpdateDate = DateTime.Now.ToShamsi()
                };

                _context.Wallets.Update(wallet);
                await _context.WalletTransactions.AddAsync(transaction);
                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();
                result.ID = transaction.ID;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        public async Task<BitResultObject> PayBookingAsync(long customerId, long bookingId, long discountId = 0, string description = "")
        {
            var result = new BitResultObject();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _billingRep.AcquireLockAsync();
                var bookingExists = await _context.Bookings.AnyAsync(x => x.ID == bookingId && x.CustomerID == customerId &&
                    !x.IsCancelled && x.Status != "2" && x.Status != "3" && x.Status != "5");
                if (!bookingExists)
                {
                    result.Status = false;
                    result.ErrorMessage = "رزرو برای این مشتری یافت نشد";
                    return result;
                }

                var calcPayment = await _paymentRep.CalculatePaymentAsync(customerId, bookingId, discountId);
                if (!calcPayment.Status || calcPayment.Result == null)
                {
                    result.Status = false;
                    result.ErrorMessage = calcPayment.ErrorMessage;
                    return result;
                }

                var payableAmount = calcPayment.Result.PayedAmount;
                var wallet = await GetOrCreateWalletAsync(_context, customerId);
                if (wallet.Balance < payableAmount)
                {
                    result.Status = false;
                    result.ErrorMessage = "موجودی کیف پول کافی نیست";
                    return result;
                }

                var now = DateTime.Now.ToShamsi();
                var payment = new Payment
                {
                    CreateDate = now,
                    UpdateDate = now,
                    DepositAmount = calcPayment.Result.DepositAmount,
                    TotalServiceAmount = calcPayment.Result.TotalServiceAmount,
                    PlarformAmount = calcPayment.Result.PlatformAmount,
                    WorkerAmount = calcPayment.Result.WorkerAmount,
                    AllPaymentAmount = calcPayment.Result.AllPaymentAmount,
                    PayedAmount = calcPayment.Result.PayedAmount,
                    RemainAmount = calcPayment.Result.RemainAmount,
                    DiscountedServiceAmount = calcPayment.Result.DiscountedServiceAmount,
                    VatAmount = calcPayment.Result.VatAmount,
                    PaymentDate = now,
                    PaymentFinished = calcPayment.Result.RemainAmount <= 0,
                    DiscountID = calcPayment.Result.AppliedDiscountID,
                    Description = description,
                    PaymentBookings = new List<PaymentBooking>
                    {
                        new PaymentBooking { BookingID = bookingId }
                    },
                    PaymentDetails = calcPayment.Result.workerServiceWithDiscountDtos.Select(d => new PaymentDetail
                    {
                        CreateDate = now,
                        UpdateDate = now,
                        Description = description,
                        BookingID = d.BookingID,
                        WorkerID = d.WorkerID,
                        ServiceManagementID = d.ServiceManagementID,
                        WorkerServicePriceVariantID = d.WorkerServicePriceVariantID,
                        AppliedOptionSummary = d.AppliedOptionSummary,
                        WorkerServiceAmount = d.ServicePrice,
                        DiscountAmount = d.ServicePrice - d.PriceAfterDiscount,
                        DiscountPercent = d.DiscountPercent,
                        OptionValues = d.AppliedOptionValueIDs.Select(optionValueId => new PaymentDetailOptionValue
                        {
                            ServiceOptionValueID = optionValueId
                        }).ToList()
                    }).ToList()
                };

                payment.SetFinancialStatus(payment.PaymentFinished ? PaymentStatusLevel.Paid :
                    payableAmount > 0 ? PaymentStatusLevel.PartiallyPaid : PaymentStatusLevel.Pending);
                await _context.Payments.AddAsync(payment);
                await _context.SaveChangesAsync();

                var referenceNumber = Guid.NewGuid().ToString("N");
                var paymentHistory = new PaymentHistory
                {
                    CreateDate = now,
                    UpdateDate = now,
                    PaymentID = payment.ID,
                    PaymentMethod = (int)PaymentMethod.Wallet,
                    PaymentDate = now,
                    Amount = payableAmount,
                    PaymentStatus = true,
                    GatewayName = "Wallet",
                    TrackingNumber = referenceNumber,
                    Description = description
                };
                await _context.PaymentHistories.AddAsync(paymentHistory);

                wallet.Balance -= payableAmount;
                wallet.UpdateDate = now;
                _context.Wallets.Update(wallet);

                var walletTransaction = new WalletTransaction
                {
                    CreateDate = now,
                    UpdateDate = now,
                    WalletID = wallet.ID,
                    BookingID = bookingId,
                    PaymentID = payment.ID,
                    Amount = payableAmount,
                    TransactionType = "payment",
                    Status = "success",
                    TransactionDate = now,
                    ReferenceNumber = referenceNumber,
                    Description = description
                };
                await _context.WalletTransactions.AddAsync(walletTransaction);
                await _context.SaveChangesAsync();
                var bookingStatus = await _bookingRep.UpdatePaymentBookingsStatus(paymentHistory);
                if (!bookingStatus.Status) throw new InvalidOperationException(bookingStatus.ErrorMessage);
                await transaction.CommitAsync();

                result.ID = payment.ID;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return result;
        }

        internal static async Task<Wallet> GetOrCreateWalletAsync(NobatPlusContext context, long customerId)
        {
            var wallet = await context.Wallets.FirstOrDefaultAsync(x => x.CustomerID == customerId);
            if (wallet != null)
            {
                return wallet;
            }

            wallet = new Wallet
            {
                CustomerID = customerId,
                Balance = 0,
                IsActive = true,
                CreateDate = DateTime.Now.ToShamsi(),
                UpdateDate = DateTime.Now.ToShamsi()
            };
            await context.Wallets.AddAsync(wallet);
            await context.SaveChangesAsync();
            return wallet;
        }
    }
}
