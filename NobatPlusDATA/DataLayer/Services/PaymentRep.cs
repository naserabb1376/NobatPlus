using Domain;
using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;

namespace NobatPlusDATA.DataLayer.Services
{
    public class PaymentRep : IPaymentRep
    {

        private NobatPlusContext _context;
        private readonly IBillingRep _billingRep;
        public PaymentRep(NobatPlusContext context, IBillingRep billingRep)
        {
            _context = context;
            _billingRep = billingRep;
        }

        public async Task<BitResultObject> AddPaymentAsync(Payment Payment, PaymentProviderScope? provider = null)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _billingRep.AcquireLockAsync();
                if (provider != null)
                {
                    var customer = await RequireManagedPaymentCustomerAsync(Payment, provider);
                    Payment.OwnerPersonID = customer.PersonId;
                }
                bool isUniquePayment = await IsUniquePayment(Payment);
                if (!isUniquePayment)
                {
                    throw new Exception("یک یا چند رزرو انتخاب‌شده تکراری هستند یا قبلاً در پرداخت دیگری ثبت شده‌اند. لطفاً اطلاعات رزروها را بررسی کنید.");
                }
                await _context.Payments.AddAsync(Payment);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = Payment.ID;
                _context.Entry(Payment).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
           
        }

        public async Task<BitResultObject> EditPaymentAsync(Payment Payment, PaymentProviderScope? provider = null)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _billingRep.AcquireLockAsync();
                if (provider != null)
                {
                    var customer = await RequireManagedPaymentCustomerAsync(Payment, provider);
                    if (!await _billingRep.CanAccessPaymentAsync(Payment.ID, provider.PersonId, false, provider) ||
                        !await _context.Payments.AnyAsync(x => x.ID == Payment.ID && x.PaymentBookings.Any() &&
                            x.PaymentBookings.All(link => link.Booking.CustomerID == customer.CustomerId)))
                        throw new InvalidOperationException("ویرایش پرداخت برای این نوبت‌ها مجاز نیست");
                }
                bool isUniquePayment = await IsUniquePayment(Payment);
                if (!isUniquePayment)
                {
                    throw new Exception("یک یا چند رزرو انتخاب‌شده تکراری هستند یا قبلاً در پرداخت دیگری ثبت شده‌اند. لطفاً اطلاعات رزروها را بررسی کنید.");
                }
                var original = await _context.Payments.AsNoTracking().SingleAsync(x => x.ID == Payment.ID);
                if (original.Purpose != PaymentPurposes.Service || original.PaymentFinished || original.PayedAmount > 0 ||
                    await _context.PaymentBookings.AnyAsync(x => x.PaymentID == Payment.ID && x.FinancialClosedAt != null) ||
                    await _context.PaymentHistories.AnyAsync(x => x.PaymentID == Payment.ID && (x.PaymentStatus || x.GatewayRequestState == "creating" || x.GatewayRequestState == "requested")))
                    throw new InvalidOperationException("پرداخت دارای سابقه مالی یا درخواست درگاه قابل ویرایش نیست");
                Payment.Purpose = original.Purpose; Payment.OwnerPersonID = original.OwnerPersonID; Payment.CurrencyCode = original.CurrencyCode;
                if (Payment.PaymentDetails != null && Payment.PaymentDetails.Any())
                {
                    var oldDetails = await _context.PaymentDetails
                        .Where(x => x.PaymentID == Payment.ID)
                        .ToListAsync();

                    if (oldDetails.Any())
                    {
                        _context.PaymentDetails.RemoveRange(oldDetails);
                    }

                    foreach (var detail in Payment.PaymentDetails)
                    {
                        detail.PaymentID = Payment.ID;
                    }
                }

                if (Payment.PaymentBookings != null && Payment.PaymentBookings.Any())
                {
                    var requestedBookingIds = Payment.PaymentBookings.Select(x => x.BookingID).ToHashSet();
                    var oldBookings = await _context.PaymentBookings
                        .Where(x => x.PaymentID == Payment.ID)
                        .ToListAsync();

                    var existingBookingIds = oldBookings.Select(x => x.BookingID).ToHashSet();
                    _context.PaymentBookings.RemoveRange(oldBookings.Where(x => !requestedBookingIds.Contains(x.BookingID)));
                    _context.PaymentBookings.AddRange(requestedBookingIds.Except(existingBookingIds)
                        .Select(id => new PaymentBooking { PaymentID = Payment.ID, BookingID = id }));
                    Payment.PaymentBookings.Clear();
                }

                _context.Payments.Update(Payment);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = Payment.ID;
                _context.Entry(Payment).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }

        public async Task<BitResultObject> ExistPaymentAsync(long PaymentId)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                result.Status = await _context.Payments
                .AsNoTracking()
                .AnyAsync(x => x.ID == PaymentId);
                result.ID = PaymentId;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }

        public async Task<ListResultObject<Payment>> GetAllPaymentsAsync(long bookingId = 0, long customerId = 0, long discountId = 0, int paymentIncludes = 0, int pageIndex = 1, int pageSize = 20, string searchText = "", string sortQuery = "", PaymentStatusLevel? statusLevel = null, DateTime? fromDate = null, DateTime? toDate = null, long ownerPersonId = 0, long providerId = 0, bool includeProviderMembers = false)
        {
            ListResultObject<Payment> results = new ListResultObject<Payment>();
            try
            {
                IQueryable<Payment> query = _context.Payments
                    .Include(x => x.PaymentDetails).ThenInclude(x=> x.Worker).ThenInclude(x=> x.Person)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.ServiceManagement)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.WorkerService)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.WorkerServicePriceVariant)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.OptionValues).ThenInclude(x => x.ServiceOptionValue).ThenInclude(x => x.ServiceOption)
                    .Include(x => x.PaymentBookings).ThenInclude(x => x.Booking).ThenInclude(x => x.Customer).ThenInclude(x => x.Person)
                    .Include(x => x.PaymentBookings).ThenInclude(x => x.Booking).ThenInclude(x => x.Worker).ThenInclude(x => x.Person)
                        .AsNoTracking();

                if (ownerPersonId > 0)
                {
                    query = query.Where(x => x.OwnerPersonID == ownerPersonId ||
                        (x.OwnerPersonID == null && x.PaymentBookings.Any() && x.PaymentBookings.All(pb => pb.Booking.Customer.PersonID == ownerPersonId)) ||
                        (providerId > 0 && x.Purpose == PaymentPurposes.Service && x.PaymentBookings.Any(pb =>
                            pb.Booking.WorkerID == providerId ||
                            (includeProviderMembers && pb.Booking.Worker.WorkerParentID == providerId))));
                }
                else if (customerId > 0)
                {
                    query = query.Where(x => x.PaymentBookings.Any(pb => pb.Booking.CustomerID == customerId));
                }

                if (bookingId > 0)
                {
                    query = query.Where(x => x.PaymentBookings.Any(pb => pb.BookingID == bookingId &&
                        (providerId <= 0 || x.OwnerPersonID == ownerPersonId ||
                         (x.OwnerPersonID == null && x.PaymentBookings.All(link => link.Booking.Customer.PersonID == ownerPersonId)) ||
                         pb.Booking.WorkerID == providerId ||
                         (includeProviderMembers && pb.Booking.Worker.WorkerParentID == providerId))));
                }
                if (discountId > 0)
                {
                    query = query.Where(x => x.DiscountID == discountId);

                }
                if (paymentIncludes == 0)
                {
                    query = query.Where(x => !x.PaymentFinished);

                }

                if (paymentIncludes == 1)
                {
                    query = query.Where(x => x.PaymentFinished);

                }

                if (statusLevel.HasValue)
                    query = query.Where(PaymentStatusLevels.Filter(statusLevel.Value));

                if (fromDate.HasValue)
                {
                    query = query.Where(x => x.PaymentDate >= fromDate.Value);
                }

                if (toDate.HasValue)
                {
                    var endDate = toDate.Value.Date.AddDays(1).AddTicks(-1);
                    query = query.Where(x => x.PaymentDate <= endDate);
                }

                if (!string.IsNullOrWhiteSpace(searchText) && providerId > 0)
                {
                    query = query.Where(x => x.PaymentStatus.Contains(searchText) || x.PaymentBookings.Any(pb =>
                        (x.OwnerPersonID == ownerPersonId ||
                         (x.OwnerPersonID == null && x.PaymentBookings.All(link => link.Booking.Customer.PersonID == ownerPersonId)) ||
                         pb.Booking.WorkerID == providerId ||
                         (includeProviderMembers && pb.Booking.Worker.WorkerParentID == providerId)) &&
                        (pb.BookingID.ToString().Contains(searchText) ||
                         pb.Booking.Customer.Person.FirstName.Contains(searchText) ||
                         pb.Booking.Customer.Person.LastName.Contains(searchText) ||
                         pb.Booking.Customer.Person.PhoneNumber.Contains(searchText) ||
                         pb.Booking.Worker.WorkerName.Contains(searchText) ||
                         pb.Booking.Worker.Person.FirstName.Contains(searchText) ||
                         pb.Booking.Worker.Person.LastName.Contains(searchText) ||
                         pb.Booking.Worker.Person.PhoneNumber.Contains(searchText))));
                }
                else if (!string.IsNullOrWhiteSpace(searchText))
                {
                    query = query
                           .Where(x =>
                               (
                                   (!string.IsNullOrEmpty(x.PaymentStatus.ToString()) && x.PaymentStatus.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.Description) && x.Description.Contains(searchText)) ||
                                   x.PaymentBookings.Any(pb =>
                                       pb.BookingID.ToString().Contains(searchText) ||
                                       pb.Booking.Customer.Person.FirstName.Contains(searchText) ||
                                       pb.Booking.Customer.Person.LastName.Contains(searchText) ||
                                       pb.Booking.Customer.Person.PhoneNumber.Contains(searchText) ||
                                       pb.Booking.Worker.WorkerName.Contains(searchText) ||
                                       pb.Booking.Worker.Person.FirstName.Contains(searchText) ||
                                       pb.Booking.Worker.Person.LastName.Contains(searchText) ||
                                       pb.Booking.Worker.Person.PhoneNumber.Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.DepositAmount.ToString()) && x.DepositAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.AllPaymentAmount.ToString()) && x.AllPaymentAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.TotalServiceAmount.ToString()) && x.TotalServiceAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.PlarformAmount.ToString()) && x.PlarformAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.WorkerAmount.ToString()) && x.WorkerAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.DiscountedServiceAmount.ToString()) && x.DiscountedServiceAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.PayedAmount.ToString()) && x.PayedAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.RemainAmount.ToString()) && x.RemainAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.VatAmount.ToString()) && x.VatAmount.ToString().Contains(searchText)) ||
                                   (!string.IsNullOrEmpty(x.PaymentDate.ToString()) && x.PaymentDate.ToString().Contains(searchText)) ||
                                   (x.CreateDate.HasValue && x.CreateDate.Value.ToString().Contains(searchText)) ||
                                   (x.UpdateDate.HasValue && x.UpdateDate.Value.ToString().Contains(searchText))
                               )
                           );
                }

                results.TotalCount = query.Count();
                results.PageCount = DbTools.GetPageCount(results.TotalCount, pageSize);
                results.Results = await query.OrderByDescending(x => x.CreateDate)
                .SortBy(sortQuery).ToPaging(pageIndex, pageSize)
                .ToListAsync();
            }
            catch (Exception ex)
            {
                results.Status = false;
                results.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return results;
            
        }

        public async Task<RowResultObject<Payment>> GetPaymentByIdAsync(long PaymentId)
        {
            RowResultObject<Payment> result = new RowResultObject<Payment>();
            try
            {
                result.Result = await _context.Payments
                    .Include(x=> x.PaymentDetails).ThenInclude(x => x.Worker).ThenInclude(x=> x.Person)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.ServiceManagement)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.WorkerService)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.WorkerServicePriceVariant)
                    .Include(x => x.PaymentDetails).ThenInclude(x => x.OptionValues).ThenInclude(x => x.ServiceOptionValue).ThenInclude(x => x.ServiceOption)
                    .Include(x => x.PaymentBookings).ThenInclude(x => x.Booking).ThenInclude(x => x.Customer).ThenInclude(x => x.Person)
                    .Include(x => x.PaymentBookings).ThenInclude(x => x.Booking).ThenInclude(x => x.Worker).ThenInclude(x => x.Person)
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.ID == PaymentId);
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
           
        }

        public async Task<BitResultObject> RemovePaymentAsync(Payment Payment)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _billingRep.AcquireLockAsync();
                if (Payment.Purpose != PaymentPurposes.Service || Payment.PaymentFinished || Payment.PayedAmount > 0 ||
                    await _context.PaymentBookings.AnyAsync(x => x.PaymentID == Payment.ID && x.FinancialClosedAt != null) ||
                    await _context.PaymentHistories.AnyAsync(x => x.PaymentID == Payment.ID))
                    throw new InvalidOperationException("پرداخت دارای سابقه مالی قابل حذف نیست");
                _context.Payments.Remove(Payment);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = Payment.ID;
                _context.Entry(Payment).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }

        public async Task<BitResultObject> RemovePaymentAsync(long PaymentId, PaymentProviderScope? provider = null)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                await _billingRep.AcquireLockAsync();
                if (provider != null && !await _billingRep.CanAccessPaymentAsync(PaymentId, provider.PersonId, false, provider))
                    throw new InvalidOperationException("دسترسی به پرداخت مجاز نیست");
                var payment = await _context.Payments.SingleOrDefaultAsync(x => x.ID == PaymentId);
                if (payment == null)
                    throw new InvalidOperationException("پرداخت یافت نشد");
                result = await RemovePaymentAsync(payment);
                if (result.Status) await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }

        public async Task<PaymentBookingCustomer?> GetManagedPaymentCustomerAsync(List<long> bookingIds, PaymentProviderScope provider)
        {
            if (bookingIds.Count == 0) return null;
            var managed = BillingRep.ManagedPaymentWorkers(_context, provider);
            var bookings = await _context.Bookings.AsNoTracking()
                .Where(x => bookingIds.Contains(x.ID) && !x.IsCancelled && x.Status != "2" && managed.Contains(x.WorkerID))
                .Select(x => new { x.CustomerID, x.Customer.PersonID })
                .ToListAsync();
            if (bookings.Count != bookingIds.Count || bookings.Any(x => x.CustomerID != bookings[0].CustomerID))
                return null;
            return new PaymentBookingCustomer(bookings[0].CustomerID, bookings[0].PersonID);
        }

        private async Task<PaymentBookingCustomer> RequireManagedPaymentCustomerAsync(Payment payment, PaymentProviderScope provider)
        {
            var bookingIds = payment.PaymentBookings.Select(x => x.BookingID).ToList();
            var customer = await GetManagedPaymentCustomerAsync(bookingIds, provider);
            var managed = await BillingRep.ManagedPaymentWorkers(_context, provider).ToListAsync();
            if (customer == null || payment.Purpose != PaymentPurposes.Service ||
                !bookingIds.ToHashSet().SetEquals(payment.PaymentDetails.Select(x => x.BookingID)) ||
                payment.PaymentDetails.Any(x => !managed.Contains(x.WorkerID)))
                throw new InvalidOperationException("گزینش نوبت برای این پرداخت مجاز نیست");
            return customer;
        }

        public async Task<RowResultObject<CalcPaymentDTO>> CalculatePaymentAsync(long customerId,long bookingId,long discountId)
        {
            return await CalculatePaymentAsync(customerId, new List<long> { bookingId }, discountId);
        }

        public async Task<RowResultObject<CalcPaymentDTO>> CalculatePaymentAsync(long customerId, List<long> bookingIds, long discountId)
        {
            RowResultObject<CalcPaymentDTO> result = new RowResultObject<CalcPaymentDTO>();
            result.Result = new CalcPaymentDTO();
            try
            {
                bookingIds = bookingIds
                    .Where(x => x > 0)
                    .Distinct()
                    .ToList();

                if (!bookingIds.Any())
                {
                    result.Status = false;
                    result.ErrorMessage = "حداقل یک رزرو باید انتخاب شود";
                    return result;
                }

                var invalidBookingExists = await _context.Bookings
                    .AsNoTracking()
                    .AnyAsync(x => bookingIds.Contains(x.ID) && x.CustomerID != customerId);

                if (invalidBookingExists)
                {
                    result.Status = false;
                    result.ErrorMessage = "یک یا چند رزرو متعلق به این مشتری نیست";
                    return result;
                }

                if (await _context.Bookings.AnyAsync(x => bookingIds.Contains(x.ID) &&
                    (x.IsCancelled || x.Status == "2" || x.Status == "3" || x.Status == "5" ||
                     x.PaymentBookings.Any(p => p.FinancialClosedAt != null))))
                {
                    result.Status = false;
                    result.ErrorMessage = "برای نوبت نهایی‌شده یا نیازمند جابه‌جایی نمی‌توان پرداخت جدید ثبت کرد";
                    return result;
                }

                var (ssService, discountEligible, discountApplied) =
                    await CalculateBookingServicePricesAsync(customerId, bookingIds, discountId);
                if (!ssService.Any())
                {
                    result.Status = false;
                    result.ErrorMessage = "خدمتی برای این رزرو یافت نشد";
                    return result;
                }

                if (discountId > 0 && !discountEligible)
                {
                    result.Status = false;
                    result.ErrorMessage = "این تخفیف برای خدمات انتخاب‌شده قابل استفاده نیست";
                    return result;
                }

                decimal total = ssService.Sum(x => x.ServicePrice);
                decimal discounted = ssService.Sum(x => x.PriceAfterDiscount);
                decimal deposit = ssService.Sum(x => x.PriceAfterDiscount * x.DepositPercent / 100);
                // Platform booking fees belong to Billing, not the customer's service invoice.
                decimal platform = 0;
                decimal worker = discounted;
                decimal allPay = discounted + platform;
                var vatpercentRow = await _context.Settings.FirstOrDefaultAsync(s => s.Key.ToLower() == "vatpercent");
                int vatPercent = vatpercentRow != null ? int.Parse(vatpercentRow.Value) : 0;
                decimal vatAmount = allPay * vatPercent / 100;
                allPay += vatAmount;

                result.Result.WorkerAmount = worker;
                result.Result.DepositAmount = deposit;
                result.Result.TotalServiceAmount = total;
                result.Result.DiscountedServiceAmount = discounted;
                result.Result.AllPaymentAmount = allPay;
                result.Result.PlatformAmount =  platform ;
                result.Result.VatAmount =  vatAmount ;
                result.Result.PayedAmount =  vatAmount + deposit + platform ;
                result.Result.RemainAmount = allPay - result.Result.PayedAmount;
                result.Result.AppliedDiscountID = discountApplied ? discountId : 0;
                result.Result.workerServiceWithDiscountDtos = ssService;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;

        }


        public async Task<List<WorkerServiceWithDiscountDto>> GetAllWorkerServicesAsync(
long customerId = 0,
long bookingId = 0,
long discountId = 0
)
        {
            return await GetAllWorkerServicesAsync(customerId, new List<long> { bookingId }, discountId);
        }

        public async Task<List<WorkerServiceWithDiscountDto>> GetAllWorkerServicesAsync(
long customerId,
List<long> bookingIds,
long discountId = 0
)
        {
            var (items, _, _) = await CalculateBookingServicePricesAsync(customerId, bookingIds, discountId);
            return items;
        }

        private async Task<(List<WorkerServiceWithDiscountDto> Items, bool DiscountEligible, bool DiscountApplied)>
            CalculateBookingServicePricesAsync(long customerId, List<long> bookingIds, long discountId)
        {
            var results = new List<WorkerServiceWithDiscountDto>();
            var discountEligible = false;
            var discountApplied = false;
            try
            {
                var now = DateTime.Now.ToShamsi();
                bookingIds = bookingIds.Where(x => x > 0).Distinct().ToList();

                var serviceItems = await (
                    from b in _context.Bookings.AsNoTracking()
                    join bs in _context.BookingServices.AsNoTracking()
                        on b.ID equals bs.BookingID
                    join ss in _context.WorkerServices.AsNoTracking()
                        on new { b.WorkerID, bs.ServiceManagementID }
                        equals new { ss.WorkerID, ss.ServiceManagementID }
                    where bookingIds.Contains(b.ID)
                    select new
                {
                    BookingID = b.ID,
                    WorkerID = ss.WorkerID,
                    ServiceManagementID = ss.ServiceManagementID,

                    ServiceTitle = ss.ServiceManagement.ServiceName,
                    ServiceDescription = ss.ServiceManagement.Description ?? "",

                    WorkshopName = ss.Worker.WorkerName,
                    WorkerName = $"{ss.Worker.Person.FirstName} {ss.Worker.Person.LastName}",

                    ServicePrice = ss.ServicePrice,
                    ServiceDuration = ss.ServiceDuration,
                    DepositPercent = ss.DepositPercent,
                    HasDynamicPricing = ss.HasDynamicPricing,
                    bs.WorkerServicePriceVariantID,
                    bs.UnitPriceSnapshot,
                    bs.DiscountPercentSnapshot,
                    bs.PriceAfterDiscountSnapshot,
                    bs.DepositPercentSnapshot,
                    bs.DurationMinutesSnapshot
                })
                    .OrderByDescending(x => x.ServiceManagementID)
                    .ToListAsync();

                foreach (var item in serviceItems)
                {
                    var resolvedPricing = await ResolvePricingAsync(
                        item.BookingID,
                        item.WorkerID,
                        item.ServiceManagementID,
                        item.ServicePrice,
                        item.ServiceDuration,
                        item.DepositPercent,
                        item.HasDynamicPricing);

                    if (item.UnitPriceSnapshot.HasValue)
                    {
                        resolvedPricing = new ResolvedServicePricing(
                            item.UnitPriceSnapshot.Value,
                            item.DurationMinutesSnapshot.HasValue ? TimeSpan.FromMinutes(item.DurationMinutesSnapshot.Value) : resolvedPricing.Duration,
                            item.DepositPercentSnapshot ?? resolvedPricing.DepositPercent,
                            item.WorkerServicePriceVariantID,
                            resolvedPricing.OptionValueIds,
                            resolvedPricing.OptionSummary);
                    }

                    var bookingPercent = item.DiscountPercentSnapshot;
                    if (!bookingPercent.HasValue && !item.PriceAfterDiscountSnapshot.HasValue)
                    {
                        // Older bookings do not have a stored discount.
                        bookingPercent = await GetApplicableDiscountPercentsQuery(
                                item.WorkerID, item.ServiceManagementID, customerId, 0, now)
                            .Select(x => (int?)x).MaxAsync();
                    }

                    var requestedPercent = discountId > 0
                        ? await GetApplicableDiscountPercentsQuery(
                                item.WorkerID, item.ServiceManagementID, customerId, discountId, now)
                            .Select(x => (int?)x).MaxAsync()
                        : null;

                    var (discountPercent, priceAfterDiscount, usedRequestedDiscount) = ChooseServiceDiscount(
                        resolvedPricing.Price, bookingPercent, item.PriceAfterDiscountSnapshot, requestedPercent);
                    discountEligible |= requestedPercent.HasValue;
                    discountApplied |= usedRequestedDiscount;

                    results.Add(new WorkerServiceWithDiscountDto
                    {
                        WorkerID = item.WorkerID,
                        ServiceManagementID = item.ServiceManagementID,
                        BookingID = item.BookingID,
                        ServiceTitle = item.ServiceTitle,
                        ServiceDescription = item.ServiceDescription,
                        WorkshopName = item.WorkshopName,
                        WorkerName = item.WorkerName,
                        ServicePrice = resolvedPricing.Price,
                        ServiceDuration = resolvedPricing.Duration,
                        DepositPercent = resolvedPricing.DepositPercent,
                        HasDynamicPricing = item.HasDynamicPricing,
                        WorkerServicePriceVariantID = resolvedPricing.VariantId,
                        AppliedOptionValueIDs = resolvedPricing.OptionValueIds,
                        AppliedOptionSummary = resolvedPricing.OptionSummary,
                        DiscountPercent = discountPercent,
                        PriceAfterDiscount = priceAfterDiscount
                    });
                }
            }
            catch
            {
                throw;
            }

            return (results, discountEligible, discountApplied);
        }

        internal static (int Percent, decimal FinalPrice, bool UsedRequestedDiscount) ChooseServiceDiscount(
            decimal basePrice, int? bookingPercent, decimal? bookingFinalPrice, int? requestedPercent)
        {
            var originalPercent = Math.Clamp(bookingPercent ??
                (bookingFinalPrice.HasValue && basePrice > 0
                    ? (int)Math.Round(Math.Clamp((basePrice - bookingFinalPrice.Value) * 100m / basePrice, 0m, 100m))
                    : 0), 0, 100);
            var originalFinalPrice = bookingFinalPrice ?? basePrice * (1m - originalPercent / 100m);
            if (requestedPercent is >= 1 and <= 100)
            {
                var requestedFinalPrice = basePrice * (1m - requestedPercent.Value / 100m);
                if (requestedFinalPrice < originalFinalPrice)
                    return (requestedPercent.Value, requestedFinalPrice, true);
            }

            return (originalPercent, originalFinalPrice, false);
        }


        private async Task<ResolvedServicePricing> ResolvePricingAsync(
            long bookingId,
            long workerId,
            long serviceManagementId,
            decimal basePrice,
            TimeSpan baseDuration,
            int baseDepositPercent,
            bool hasDynamicPricing)
        {
            var optionValueIds = await _context.BookingServiceOptionValues
                .AsNoTracking()
                .Where(x => x.BookingID == bookingId && x.ServiceManagementID == serviceManagementId)
                .Select(x => x.ServiceOptionValueID)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            if (!hasDynamicPricing || !optionValueIds.Any())
            {
                return new ResolvedServicePricing(basePrice, baseDuration, baseDepositPercent, null, optionValueIds, await BuildOptionSummaryAsync(optionValueIds));
            }

            var variants = await _context.WorkerServicePriceVariants
                .AsNoTracking()
                .Include(x => x.OptionValues)
                .Where(x => x.WorkerID == workerId &&
                            x.ServiceManagementID == serviceManagementId &&
                            x.IsActive && x.BookingTagID == null)
                .ToListAsync();

            var matchedVariant = variants.FirstOrDefault(x =>
                x.OptionValues.Select(ov => ov.ServiceOptionValueID).OrderBy(id => id).SequenceEqual(optionValueIds));

            if (matchedVariant == null)
            {
                return new ResolvedServicePricing(basePrice, baseDuration, baseDepositPercent, null, optionValueIds, await BuildOptionSummaryAsync(optionValueIds));
            }

            return new ResolvedServicePricing(
                matchedVariant.Price,
                matchedVariant.Duration,
                matchedVariant.DepositPercent,
                matchedVariant.ID,
                optionValueIds,
                await BuildOptionSummaryAsync(optionValueIds));
        }

        private async Task<string> BuildOptionSummaryAsync(List<long> optionValueIds)
        {
            if (optionValueIds == null || !optionValueIds.Any())
                return "";

            var optionValues = await _context.ServiceOptionValues
                .AsNoTracking()
                .Where(x => optionValueIds.Contains(x.ID))
                .Select(x => new
                {
                    x.ValueName,
                    x.ServiceOption.OptionName,
                    OptionSortOrder = x.ServiceOption.SortOrder,
                    ValueSortOrder = x.SortOrder
                })
                .ToListAsync();

            return string.Join("، ", optionValues
                .OrderBy(x => x.OptionSortOrder)
                .ThenBy(x => x.ValueSortOrder)
                .Select(x => $"{x.OptionName}: {x.ValueName}"));
        }

        private record ResolvedServicePricing(
            decimal Price,
            TimeSpan Duration,
            int DepositPercent,
            long? VariantId,
            List<long> OptionValueIds,
            string OptionSummary);

        private IQueryable<int> GetApplicableDiscountPercentsQuery(
  long workerId,
  long serviceManagementId,
  long customerId,
  long discountId,
  DateTime now
)
        {
            // حالت 1: تخفیف‌های سرویس
            var serviceDiscounts =
                from sd in _context.ServiceDiscounts
                join d in _context.Discounts on sd.DiscountId equals d.ID
                where sd.ServiceManagementId == serviceManagementId
                      && (sd.WorkerId == null || sd.WorkerId <= 0 || sd.WorkerId == workerId)
                      && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100
                      && d.StartDate <= now && d.EndDate >= now
                      && (
                            (discountId <= 0 && d.CodeRequired == false) ||
                            (discountId > 0 && d.ID == discountId)
                         )
                select d.DiscountAmount;

            // حالت 2: تخفیف‌های مشتری
            var customerDiscounts =
                from cd in _context.CustomerDiscounts
                join d in _context.Discounts on cd.DiscountId equals d.ID
                where (customerId > 0 && cd.CustomerId == customerId)
                      && (cd.WorkerId <= 0 || cd.WorkerId == workerId)
                      && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100
                      && d.StartDate <= now && d.EndDate >= now
                      && (
                            (discountId <= 0 && d.CodeRequired == false) ||
                            (discountId > 0 && d.ID == discountId)
                         )
                select d.DiscountAmount;

            // حالت 3: تخفیف‌های عمومی (assignment)
            var assignmentDiscounts =
                from da in _context.DiscountAssignments
                join d in _context.Discounts on da.DiscountId equals d.ID
                where (da.WorkerId == workerId
                       // اگر می‌خوای AdminId هم "عمومی" حساب شود:
                       || ((da.WorkerId == null || da.WorkerId <= 0) && da.AdminId != null && da.AdminId > 0))
                      && !d.ServiceDiscounts.Any()
                      && !d.CustomerDiscounts.Any()
                      && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100
                      && d.StartDate <= now && d.EndDate >= now
                      && (
                            (discountId <= 0 && d.CodeRequired == false) ||
                            (discountId > 0 && d.ID == discountId)
                         )
                select d.DiscountAmount;

            return serviceDiscounts
                .Concat(customerDiscounts)
                .Concat(assignmentDiscounts);
        }



        private async Task<bool> IsUniquePayment(Payment payment)
        {
            try
            {
                if (payment.PaymentBookings == null ||
                    !payment.PaymentBookings.Any())
                    return true;

                var bookingIds = payment.PaymentBookings
                    .Select(x => x.BookingID)
                    .ToList();

                // بررسی تکراری بودن BookingID در لیست ورودی
                if (bookingIds.Count != bookingIds.Distinct().Count())
                    return false;
                if (await _context.Bookings.AnyAsync(x => bookingIds.Contains(x.ID) &&
                    (x.IsCancelled || x.Status == "2" || x.Status == "3" || x.Status == "5")))
                    return false;

                // بررسی تکراری بودن BookingID در دیتابیس
                if (payment.ID > 0)
                {
                    return !await _context.PaymentBookings
                        .AnyAsync(x =>
                            x.PaymentID != payment.ID &&
                            bookingIds.Contains(x.BookingID));
                }
                else
                {
                    return !await _context.PaymentBookings
                        .AnyAsync(x =>
                            bookingIds.Contains(x.BookingID));
                }
            }
            catch
            {
                return false;
            }
        }


    }
}
