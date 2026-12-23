using AutoMapper;
using Domain;
using Domains;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NobatPlusAPI.Models;
using NobatPlusAPI.Models.Authenticate;
using NobatPlusAPI.Models.Payment;
using NobatPlusAPI.Models.Public;
using NobatPlusAPI.Tools;
using NobatPlusDATA.DataLayer;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.DataLayer.Services;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using NobatPlusDATA.ViewModels;
using Parbad;
using Parbad.Gateway.ZarinPal;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using static NobatPlusDATA.Tools.DbTools;

namespace NobatPlusAPI.Controllers
{
    [Route("Payment")]
    [ApiController]
    [Authorize]
    [Produces("application/json")]

    public class PaymentController : ControllerBase
    {
        IPaymentRep _PaymentRep;
        IPaymentHistoryRep _PaymentHistoryRep;
        ICustomerRep _customerRep;
        IBookingRep _bookingRep;
        ISettingRep _settingRep;
        IWorkerServiceRep _workerServiceRep;
        ILogRep _logRep;
        private readonly IOnlinePayment _onlinePayment;
        private readonly IMapper _mapper;
        private readonly IBillingRep _billingRep;
        private readonly IWorkerRep _workerRep;
        private readonly NobatPlusContext _context;

        public PaymentController(IPaymentRep PaymentRep,IPaymentHistoryRep paymentHistoryRep,ICustomerRep customerRep,IWorkerServiceRep workerServiceRep,ILogRep logRep, IOnlinePayment onlinePayment, IMapper mapper, IBillingRep billingRep,ISettingRep settingRep,IBookingRep bookingRep, IWorkerRep workerRep, NobatPlusContext context)
        {
           _PaymentRep = PaymentRep;
            _PaymentHistoryRep = paymentHistoryRep;
            _customerRep = customerRep;
            _workerServiceRep = workerServiceRep;
           _logRep = logRep;
            _onlinePayment = onlinePayment;
            _mapper = mapper;
            _billingRep = billingRep;
            _settingRep = settingRep;
            _bookingRep = bookingRep;
            _workerRep = workerRep;
            _context = context;
        }

        [HttpPost("GetAllPayments")]
        public async Task<ActionResult<ListResultObject<PaymentVM>>> GetAllPayments_Base(GetPaymentListRequestBody requestBody)
        {
            return await GetAllPaymentsInternal(requestBody);
        }

        [HttpPost("GetPaymentById")]
        [HttpPost("GetPaymentById_Base")]
        public async Task<ActionResult<RowResultObject<PaymentVM>>> GetPaymentById_Base(GetRowRequestBody requestBody)
        {
            return await GetPaymentByIdInternal(requestBody);
        }

        [HttpPost("ExistPayment_Base")]
        public async Task<ActionResult<BitResultObject>> ExistPayment_Base(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var provider = await GetPaymentProviderScopeAsync(userId, roleId);
            if (!await _billingRep.CanAccessPaymentAsync(requestBody.ID, userId, roleId == (long)BaseRole.Admin, provider, allowPartial: true))
                return Ok(new BitResultObject { Status = false });

            var result = await _PaymentRep.ExistPaymentAsync(requestBody.ID);
            if (string.IsNullOrEmpty(result.ErrorMessage))
            {
                return Ok(result);
            }
            return BadRequest(result);
        }

        [HttpPost("AddPayment")]
        public async Task<ActionResult<BitResultObject>> AddPayment(AddEditPaymentRequestBody requestBody)
        {
            var result = new BitResultObject();

            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }

            var discountId = requestBody.DiscountID ?? 0;
            var bookingIds = NormalizeBookingIds(requestBody);
            if (!bookingIds.Any())
            {
                result.Status = false;
                result.ErrorMessage = "حداقل یک رزرو برای پرداخت انتخاب کنید";
                return BadRequest(result);
            }

            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var provider = await GetPaymentProviderScopeAsync(userId, roleId);
            var (customerId, actingProvider) = await ResolvePaymentCustomerAsync(bookingIds, requestBody.CustomerID, userId, roleId, provider);
            if (customerId <= 0) return Forbid();

            var calcPayment = await _PaymentRep.CalculatePaymentAsync(customerId, bookingIds, discountId);

            if (!calcPayment.Status)
            {
                result.Status = calcPayment.Status;
                result.ErrorMessage = calcPayment.ErrorMessage;
                return BadRequest(result);

            }

            Payment Payment = new Payment()
            {
                CreateDate = DateTime.Now.ToShamsi(),
                UpdateDate = DateTime.Now.ToShamsi(),
                DepositAmount = calcPayment.Result.PayedAmount,
                TotalServiceAmount = calcPayment.Result.TotalServiceAmount,
                PlarformAmount = calcPayment.Result.PlatformAmount,
                WorkerAmount = calcPayment.Result.WorkerAmount,
                AllPaymentAmount = calcPayment.Result.AllPaymentAmount,
                PayedAmount = 0,
                RemainAmount = calcPayment.Result.AllPaymentAmount,
                DiscountedServiceAmount = calcPayment.Result.DiscountedServiceAmount,
                VatAmount = calcPayment.Result.VatAmount,
                PaymentDate = requestBody.PaymentDate ?? DateTime.Now.ToShamsi(),
                PaymentFinished = false,
                OwnerPersonID = roleId == (long)BaseRole.Admin || actingProvider != null ? null : userId,
                DiscountID = calcPayment.Result.AppliedDiscountID,
                Description = requestBody.Description,
                PaymentBookings = bookingIds.Select(bookingId => new PaymentBooking
                {
                    BookingID = bookingId
                }).ToList(),
                PaymentDetails = calcPayment.Result.workerServiceWithDiscountDtos.Select(d=> new PaymentDetail()
                {
                    CreateDate = DateTime.Now.ToShamsi(),
                    UpdateDate = DateTime.Now.ToShamsi(),
                    Description = requestBody.Description,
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

            Payment.SetFinancialStatus(PaymentStatusLevel.Pending);
            result = await _PaymentRep.AddPaymentAsync(Payment, actingProvider);

            if (!result.Status)
            {
                return BadRequest(result);
            }


            if (result.Status)
            {
                #region AddLog

                Log log = new Log()
                {
                    CreateDate = DateTime.Now.ToShamsi(),
                    UpdateDate = DateTime.Now.ToShamsi(),
                    LogTime = DateTime.Now.ToShamsi(),
                    ActionName = this.ControllerContext.RouteData.Values["action"].ToString(),

                };
                await _logRep.AddLogAsync(log);

                #endregion


                return Ok(result);
            }
            return BadRequest(result);
        }

        [HttpPut("EditPayment_Base")]
        public async Task<ActionResult<BitResultObject>> EditPayment_Base(AddEditPaymentRequestBody requestBody)
        {
            var result = new BitResultObject();
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var isAdmin = roleId == (long)BaseRole.Admin;
            var provider = await GetPaymentProviderScopeAsync(userId, roleId);
            var canAccessAsOwner = await _billingRep.CanAccessPaymentAsync(requestBody.ID, userId, isAdmin);
            if (!canAccessAsOwner && !await _billingRep.CanAccessPaymentAsync(requestBody.ID, userId, false, provider))
                return Forbid();

            var theRow = await _PaymentRep.GetPaymentByIdAsync(requestBody.ID);
            if (!theRow.Status || theRow.Result == null)
            {
                result.Status = false;
                result.ErrorMessage = theRow.Status ? "پرداخت یافت نشد" : theRow.ErrorMessage;
                return BadRequest(result);
            }

            var discountId = requestBody.DiscountID ?? 0;
            var bookingIds = NormalizeBookingIds(requestBody);
            if (!bookingIds.Any())
            {
                result.Status = false;
                result.ErrorMessage = "حداقل یک رزرو برای پرداخت انتخاب کنید";
                return BadRequest(result);
            }

            var (customerId, actingProvider) = await ResolvePaymentCustomerAsync(bookingIds, requestBody.CustomerID, userId, roleId, provider);
            if (customerId <= 0 || (!canAccessAsOwner && actingProvider == null)) return Forbid();

            var calcPayment = await _PaymentRep.CalculatePaymentAsync(customerId, bookingIds, discountId);

            if (!calcPayment.Status)
            {
                result.Status = calcPayment.Status;
                result.ErrorMessage = calcPayment.ErrorMessage;
                return BadRequest(result);

            }

            Payment Payment = new Payment()
            {
                CreateDate = theRow.Result.CreateDate,
                UpdateDate = DateTime.Now.ToShamsi(),
                ID = requestBody.ID,
                DepositAmount = calcPayment.Result.PayedAmount,
                TotalServiceAmount = calcPayment.Result.TotalServiceAmount,
                PlarformAmount = calcPayment.Result.PlatformAmount,
                WorkerAmount = calcPayment.Result.WorkerAmount,
                AllPaymentAmount = calcPayment.Result.AllPaymentAmount,
                PayedAmount = 0,
                RemainAmount = calcPayment.Result.AllPaymentAmount,
                DiscountedServiceAmount = calcPayment.Result.DiscountedServiceAmount,
                VatAmount = calcPayment.Result.VatAmount,
                PaymentDate = requestBody.PaymentDate ?? DateTime.Now.ToShamsi(),
                PaymentFinished = false,
                DiscountID = calcPayment.Result.AppliedDiscountID,
                Description = requestBody.Description,
                PaymentBookings = bookingIds.Select(bookingId => new PaymentBooking
                {
                    PaymentID = requestBody.ID,
                    BookingID = bookingId
                }).ToList(),
                PaymentDetails = calcPayment.Result.workerServiceWithDiscountDtos.Select(d => new PaymentDetail()
                {
                    CreateDate = theRow.Result.CreateDate,
                    UpdateDate = DateTime.Now.ToShamsi(),
                    Description = requestBody.Description,
                    PaymentID = requestBody.ID,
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
            Payment.SetFinancialStatus(PaymentStatusLevel.Pending);
            result = await _PaymentRep.EditPaymentAsync(Payment, actingProvider);

            if (result.Status)
            {

                #region AddLog

                Log log = new Log()
                {
                    CreateDate = DateTime.Now.ToShamsi(),
                    UpdateDate = DateTime.Now.ToShamsi(),
                    LogTime = DateTime.Now.ToShamsi(),
                    ActionName = this.ControllerContext.RouteData.Values["action"].ToString(),

                };
                await _logRep.AddLogAsync(log);

                #endregion

                return Ok(result);
            }
            return BadRequest(result);
        }

        [HttpDelete("DeletePayment")]
        public async Task<ActionResult<BitResultObject>> DeletePayment(GetRowRequestBody requestBody)
        {
            return await DeletePaymentInternal(requestBody);
        }


        [HttpPost("SetBookingRefundDecision_Base")]
        public async Task<ActionResult<BitResultObject>> SetBookingRefundDecision_Base(SetBookingRefundDecisionRequest request)
        {
            var personId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var isAdmin = roleId == (long)BaseRole.Admin;
            var provider = await GetPaymentProviderScopeAsync(personId, roleId);
            if (!isAdmin && provider == null) return Forbid();
            if (request.RefundMethod != BookingRefundMethod.None)
                return BadRequest(new BitResultObject { Status = false, ErrorMessage = "روش استرداد را مشتری انتخاب می‌کند" });
            var result = await _billingRep.SetBookingRefundDecisionAsync(request.BookingID, request.PaymentID,
                request.RefundDecision, request.RequestID, request.Description, personId, isAdmin, provider);
            return result.Status ? Ok(result) : BadRequest(result);
        }

        [HttpPost("ChooseBookingRefundMethod_Base")]
        public async Task<ActionResult<BitResultObject>> ChooseBookingRefundMethod_Base(ChooseBookingRefundMethodRequest request)
        {
            var result = await _billingRep.ChooseBookingRefundMethodAsync(request.RefundID, request.RefundMethod, User.GetCurrentUserId());
            return result.Status ? Ok(result) : BadRequest(result);
        }

        [HttpPost("RegisterInPersonPayment")]
        public async Task<ActionResult<BitResultObject>> RegisterInPersonPayment(
            RegisterInPersonPaymentRequestBody requestBody)
        {
            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var isAdmin = roleId == (long)BaseRole.Admin;
            var provider = await GetPaymentProviderScopeAsync(userId, roleId);
            if (!await _billingRep.CanRegisterInPersonPaymentAsync(requestBody.ID, userId, isAdmin, provider))
                return Forbid();

            try
            {
                var result = await SavePaymentOutcomeAsync(true, () => _billingRep.RegisterInPersonPaymentAsync(
                    requestBody.ID, requestBody.Amount, userId, isAdmin, provider));
                return result.Status ? Ok(result) : BadRequest(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new BitResultObject { Status = false, ErrorMessage = ex.Message });
            }
        }

        [HttpPost("RequestPayment")]
        public async Task<ActionResult<RowResultObject<RequestPaymentResultBody>>> RequestPayment(RequestPaymentRequestBody requestBody)
        {
            var result = new RowResultObject<RequestPaymentResultBody>();
            long attemptId = 0;
            try
            {
                if (!ModelState.IsValid) return BadRequest(requestBody);
                var userId = User.GetCurrentUserId();
                var roleId = User.GetCurrentRoleId();
                var isAdmin = roleId == (long)BaseRole.Admin;
                var provider = await GetPaymentProviderScopeAsync(userId, roleId);
                if (!await _billingRep.CanAccessPaymentAsync(requestBody.PaymentID, userId, isAdmin, provider)) return Forbid();
                var gateway = ToolBox.GetActivePayGateway();
                if (gateway == null || string.IsNullOrWhiteSpace(gateway.GatewayName))
                    throw new InvalidOperationException("درگاه پرداخت فعال تنظیم نشده است");
                var attempt = await _billingRep.CreateGatewayAttemptAsync(requestBody.PaymentID, gateway.GatewayName,
                    userId, isAdmin, provider);
                if (!attempt.Status) return BadRequest(new RowResultObject<RequestPaymentResultBody> { Status = false, ErrorMessage = attempt.ErrorMessage });
                attemptId = attempt.ID;
                var historyRow = await _PaymentHistoryRep.GetPaymentHistoryByIdAsync(attemptId);
                if (!historyRow.Status || historyRow.Result == null) throw new InvalidOperationException(historyRow.ErrorMessage);
                var history = historyRow.Result;
                var callbackUrl = Url.Action(nameof(VerifyPayment), "Payment", new { PayId = history.ID, browserCallback = true }, Request.Scheme);
                var invoice = await _onlinePayment.RequestAsync(builder =>
                {
                    builder.SetCallbackUrl(callbackUrl).SetAmount(history.Amount).SetTrackingNumber(history.ID);
                    if (gateway.GatewayName.Equals("zarinpal", StringComparison.OrdinalIgnoreCase))
                        builder.SetZarinPalData(new ZarinPalInvoice(description: $"Payment {history.PaymentID}, attempt {history.ID}")).UseZarinPal();
                    else
                        builder.SetGateway(gateway.GatewayName);
                });
                var url = invoice.IsSucceed ? invoice.GatewayTransporter.Descriptor.Url : null;
                var saved = await _billingRep.SaveGatewayAttemptAsync(history.ID, invoice.IsSucceed, url, invoice.Message);
                if (!saved.Status) throw new InvalidOperationException(saved.ErrorMessage);
                if (!invoice.IsSucceed) throw new InvalidOperationException(invoice.Message);
                result.Result = new RequestPaymentResultBody { PaymentHistoryID = history.ID, Amount = history.Amount, PayGatewayUrl = url };
                return Ok(result);
            }
            catch (Exception ex)
            {
                if (attemptId > 0) await _billingRep.SaveGatewayAttemptAsync(attemptId, false, null, ex.Message);
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
                return BadRequest(result);
            }
        }

        [AllowAnonymous]
        [HttpGet("VerifyPayment")]
        public async Task<IActionResult> VerifyPayment(long PayId = 0, string? paymentToken = "", string? Authority = "", string? Status = "", bool browserCallback = false)
        {
            try
            {
                if (PayId <= 0) throw new InvalidOperationException("شناسه پرداخت معتبر نیست");
                var row = await _PaymentHistoryRep.GetPaymentHistoryByIdAsync(PayId);
                if (!row.Status || row.Result == null) throw new InvalidOperationException("سابقه پرداخت یافت نشد");
                var history = row.Result;
                if (history.PaymentStatus)
                    return await BuildPaymentVerificationResponseAsync(history.ID, true, history.TransactionCode, null, browserCallback);
                var invoice = await _onlinePayment.FetchAsync();
                if (invoice.TrackingNumber != history.ID || (decimal)invoice.Amount != history.Amount ||
                    !string.Equals(invoice.GatewayName, history.GatewayName, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("اطلاعات تاییدشده درگاه با درخواست پرداخت تطابق ندارد");

                string? transactionCode;
                string? message;
                if (invoice.IsAlreadyVerified)
                {
                    transactionCode = invoice.TransactionCode;
                    message = invoice.Message;
                }
                else
                {
                    if (invoice.Status != PaymentFetchResultStatus.ReadyForVerifying)
                    {
                        var failed = await SavePaymentOutcomeAsync(false, () => _billingRep.FailGatewayPaymentAsync(history.ID, invoice.Message));
                        if (!failed.Status) throw new InvalidOperationException(failed.ErrorMessage);
                        return await BuildPaymentVerificationResponseAsync(history.ID, false, null,
                            invoice.Message ?? "پرداخت قابل تایید نیست", browserCallback);
                    }
                    var verified = await _onlinePayment.VerifyAsync(invoice);
                    transactionCode = verified.TransactionCode;
                    message = verified.Message;
                    if (verified.Status != PaymentVerifyResultStatus.Succeed && verified.Status != PaymentVerifyResultStatus.AlreadyVerified)
                    {
                        var failed = await SavePaymentOutcomeAsync(false, () => _billingRep.FailGatewayPaymentAsync(history.ID, message));
                        if (!failed.Status) throw new InvalidOperationException(failed.ErrorMessage);
                        return await BuildPaymentVerificationResponseAsync(history.ID, false, null,
                            message ?? "پرداخت ناموفق بود", browserCallback);
                    }
                }
                var result = await SavePaymentOutcomeAsync(true, () =>
                    _billingRep.ConfirmGatewayPaymentAsync(history.ID, transactionCode ?? "",
                        history.ID.ToString(), !string.IsNullOrWhiteSpace(Authority) ? Authority : paymentToken, message));

                return await BuildPaymentVerificationResponseAsync(history.ID, result.Status, transactionCode,
                    result.Status ? null : result.ErrorMessage, browserCallback);
            }
            catch (Exception ex)
            {
                if (PayId > 0)
                    return await BuildPaymentVerificationResponseAsync(PayId, false, null,
                        $"{ex.Message} - {ex.InnerException?.Message}", browserCallback);
                return BadRequest(new PaymentVerificationResultBody
                {
                    Status = false,
                    Success = false,
                    PaymentVerified = false,
                    ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}"
                });
            }
        }

       

      

        #region PaymentTools

        private async Task<BitResultObject> SavePaymentOutcomeAsync(bool succeeded, Func<Task<BitResultObject>> save)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var result = await save();
            if (!result.Status) return result;

            var bookings = await _bookingRep.UpdatePaymentBookingsStatus(new PaymentHistory { ID = result.ID }, succeeded);
            if (!bookings.Status) return bookings;

            await transaction.CommitAsync();
            return result;
        }

      
        private static List<long> NormalizeBookingIds(AddEditPaymentRequestBody requestBody)
        {
            var bookingIds = requestBody.BookingIDs?
                .Where(x => x > 0)
                .ToList() ?? new List<long>();

            return bookingIds.Distinct().ToList();
        }


        private async Task<ActionResult<ListResultObject<PaymentVM>>> GetAllPaymentsInternal(GetPaymentListRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }

            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var isAdmin = roleId == (long)BaseRole.Admin;
            if (!isAdmin && userId <= 0) return Forbid();
            var (providerId, includeMembers) = await GetPaymentReadProviderAsync(userId, roleId);

            if (requestBody.PaymentLevel.HasValue && requestBody.PaymentStatusLevel.HasValue &&
                requestBody.PaymentLevel != requestBody.PaymentStatusLevel)
                return BadRequest(new BitResultObject { Status = false, ErrorMessage = "فیلترهای عددی وضعیت پرداخت با هم مطابقت ندارند" });

            var numericLevel = requestBody.PaymentLevel ?? requestBody.PaymentStatusLevel;
            PaymentStatusLevel? statusLevel = numericLevel.HasValue ? (PaymentStatusLevel)numericLevel.Value : null;
            if (statusLevel.HasValue && !Enum.IsDefined(statusLevel.Value))
                return BadRequest(new BitResultObject { Status = false, ErrorMessage = "وضعیت عددی پرداخت معتبر نیست" });
            if (!string.IsNullOrWhiteSpace(requestBody.PaymentStatus))
            {
                var textLevel = PaymentStatusLevels.FromStatus(requestBody.PaymentStatus);
                if (textLevel == PaymentStatusLevel.Unknown)
                    return BadRequest(new BitResultObject { Status = false, ErrorMessage = "وضعیت متنی پرداخت معتبر نیست" });
                if (statusLevel.HasValue && statusLevel.Value != textLevel)
                    return BadRequest(new BitResultObject { Status = false, ErrorMessage = "وضعیت عددی و متنی پرداخت با هم مطابقت ندارند" });
                statusLevel = textLevel;
            }

            var result = await _PaymentRep.GetAllPaymentsAsync(
                requestBody.BookingId,
                isAdmin ? requestBody.CustomerId ?? 0 : 0,
                requestBody.DiscountId,
                requestBody.PaymentIncludes ?? (statusLevel.HasValue ? -1 : 0),
                requestBody.PageIndex,
                requestBody.PageSize,
                requestBody.SearchText,
                providerId > 0 ? FilterProviderPaymentSort(requestBody.SortQuery) : requestBody.SortQuery,
                statusLevel,
                requestBody.FromDate,
                requestBody.ToDate,
                isAdmin ? 0 : userId,
                providerId,
                includeMembers);
            if (result.Status)
            {
                if (providerId <= 0) return Ok(_mapper.Map<ListResultObject<PaymentVM>>(result));

                return Ok(new ListResultObject<PaymentVM>
                {
                    TotalCount = result.TotalCount,
                    PageCount = result.PageCount,
                    Results = result.Results.Select(payment => MapPaymentForRead(payment, userId, providerId, includeMembers))
                        .OfType<PaymentVM>().ToList()
                });
            }
            return BadRequest(result);
        }


        private async Task<ActionResult<RowResultObject<PaymentVM>>> GetPaymentByIdInternal(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var result = await _PaymentRep.GetPaymentByIdAsync(requestBody.ID);
            if (result.Status)
            {
                var roleId = User.GetCurrentRoleId();
                var userId = User.GetCurrentUserId();
                if (result.Result == null) return NotFound();
                if (userId <= 0) return Forbid();
                var isAdmin = roleId == (long)BaseRole.Admin;
                var (providerId, includeMembers) = await GetPaymentReadProviderAsync(userId, roleId);
                var payment = isAdmin ? _mapper.Map<PaymentVM>(result.Result) : MapPaymentForRead(result.Result, userId, providerId, includeMembers);
                if (payment == null) return Forbid();
                var provider = providerId > 0 ? new PaymentProviderScope(userId, providerId, includeMembers) : null;
                var refunds = await _billingRep.GetBookingRefundSummariesAsync(payment.Bookings.Select(x => x.BookingID).ToArray(),
                    payment.ID, userId, isAdmin, provider);
                foreach (var booking in payment.Bookings)
                    booking.Refund = refunds.FirstOrDefault(x => x.BookingID == booking.BookingID);
                return Ok(new RowResultObject<PaymentVM> { Result = payment });
            }
            return BadRequest(result);
        }

        private async Task<(long ProviderId, bool IncludeMembers)> GetPaymentReadProviderAsync(long personId, long roleId)
        {
            if (roleId != (long)BaseRole.Worker && roleId != (long)BaseRole.WorkShop)
                return (0, false);

            var isWorkshop = roleId == (long)BaseRole.WorkShop;
            var profileType = isWorkshop ? nameof(BaseRole.WorkShop) : nameof(BaseRole.Worker);
            var activeId = User.GetCurrentProfileId();
            var profiles = await _workerRep.GetWorkerProfilesByPersonIdAsync(personId);
            if (!profiles.Status) return (0, false);

            var matching = profiles.Results.Where(x => string.Equals(x.ProfileType, profileType, StringComparison.OrdinalIgnoreCase));
            var candidates = activeId > 0 ? matching.Where(x => x.ID == activeId).Take(2).ToList() : matching.Take(2).ToList();
            var profile = candidates.Count == 1 ? candidates[0] : null;
            return (profile?.ID ?? 0, isWorkshop);
        }

        private async Task<PaymentProviderScope?> GetPaymentProviderScopeAsync(long personId, long roleId)
        {
            if (personId <= 0) return null;
            var (providerId, includeMembers) = await GetPaymentReadProviderAsync(personId, roleId);
            return providerId > 0 ? new PaymentProviderScope(personId, providerId, includeMembers) : null;
        }

        private async Task<(long CustomerId, PaymentProviderScope? Provider)> ResolvePaymentCustomerAsync(
            List<long> bookingIds, long requestedCustomerId, long userId, long roleId, PaymentProviderScope? provider)
        {
            if (roleId == (long)BaseRole.Admin && requestedCustomerId > 0) return (requestedCustomerId, null);
            if (provider != null)
            {
                var managedCustomer = await _PaymentRep.GetManagedPaymentCustomerAsync(bookingIds, provider);
                if (managedCustomer != null)
                    return requestedCustomerId <= 0 || requestedCustomerId == managedCustomer.CustomerId
                        ? (managedCustomer.CustomerId, provider) : (0, null);
            }

            if (userId <= 0) return (0, null);
            var customer = await _customerRep.ExistCustomerAsync(userId.ToString(), "personid");
            return (customer.Status ? customer.ID : 0, null);
        }

        private PaymentVM? MapPaymentForRead(Payment payment, long personId, long providerId, bool includeMembers)
        {
            var bookings = payment.PaymentBookings ?? new List<PaymentBooking>();
            if (payment.OwnerPersonID == personId ||
                (payment.OwnerPersonID == null && bookings.Any() && bookings.All(x => x.Booking.Customer.PersonID == personId)))
                return _mapper.Map<PaymentVM>(payment);

            if (providerId <= 0 || payment.Purpose != PaymentPurposes.Service) return null;

            bool ManagesWorker(long workerId, long parentId) => workerId == providerId || (includeMembers && parentId == providerId);
            var visibleBookings = bookings.Where(x => ManagesWorker(x.Booking.WorkerID, x.Booking.Worker.WorkerParentID)).ToList();
            if (visibleBookings.Count == 0) return null;

            var bookingIds = visibleBookings.Select(x => x.BookingID).ToHashSet();
            var details = payment.PaymentDetails ?? new List<PaymentDetail>();
            var visibleDetails = details.Where(x => bookingIds.Contains(x.BookingID) && ManagesWorker(x.WorkerID, x.Worker.WorkerParentID)).ToList();
            if (visibleBookings.Count == bookings.Count && visibleDetails.Count == details.Count)
                return _mapper.Map<PaymentVM>(payment);

            // These entities are read without tracking. Filter before mapping names and details.
            payment.PaymentBookings = visibleBookings;
            payment.PaymentDetails = visibleDetails;
            var vm = _mapper.Map<PaymentVM>(payment);
            vm.IsPartialView = true;
            vm.OwnerPersonID = null;
            vm.Description = null;
            vm.TotalServiceAmount = visibleDetails.Sum(x => x.WorkerServiceAmount);
            vm.DiscountedServiceAmount = visibleDetails.Sum(x => x.WorkerServiceAmount - x.DiscountAmount);
            vm.AllPaymentAmount = vm.DepositAmount = vm.PayedAmount = vm.RemainAmount = null;
            vm.PlatformAmount = vm.VatAmount = vm.WorkerAmount = null;
            return vm;
        }

        private static string FilterProviderPaymentSort(string? sort)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "id", "createDate", "updateDate", "paymentDate", "paymentStatus", "paymentFinished", "paymentLevel"
            };
            return string.Join(",", (sort ?? "").Split(',').Select(x => x.Trim()).Where(x =>
            {
                var parts = x.Split('-');
                return parts.Length == 2 && allowed.Contains(parts[0]) &&
                    (parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase) || parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase));
            }));
        }

        private async Task<ActionResult<BitResultObject>> DeletePaymentInternal(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var userId = User.GetCurrentUserId();
            var roleId = User.GetCurrentRoleId();
            var provider = await GetPaymentProviderScopeAsync(userId, roleId);
            if (!await _billingRep.CanAccessPaymentAsync(requestBody.ID, userId, roleId == (long)BaseRole.Admin, provider)) return Forbid();
            var result = await _PaymentRep.RemovePaymentAsync(requestBody.ID, provider);
            if (result.Status)
            {

                #region AddLog

                Log log = new Log()
                {
                    CreateDate = DateTime.Now.ToShamsi(),
                    UpdateDate = DateTime.Now.ToShamsi(),
                    LogTime = DateTime.Now.ToShamsi(),
                    ActionName = this.ControllerContext.RouteData.Values["action"].ToString(),

                };
                await _logRep.AddLogAsync(log);

                #endregion

                return Ok(result);
            }
            return BadRequest(result);
        }

        private async Task<IActionResult> BuildPaymentVerificationResponseAsync(
           long paymentHistoryId,
           bool paymentVerified,
           string? transactionCode,
           string? errorMessage,
           bool browserCallback)
        {
            var context = await _billingRep.GetPaymentVerificationContextAsync(paymentHistoryId);
            if (!context.Status || context.Result == null)
            {
                var fallback = new PaymentVerificationResultBody
                {
                    Status = false,
                    Success = false,
                    PaymentVerified = false,
                    PaymentHistoryId = paymentHistoryId,
                    ErrorMessage = context.ErrorMessage ?? errorMessage ?? "اطلاعات پرداخت یافت نشد"
                };
                if (browserCallback)
                {
                    try { return Redirect(await BuildPaymentCallbackUrl(fallback)); }
                    catch { return Ok(fallback); }
                }
                return BadRequest(fallback);
            }

            var data = context.Result;
            var response = new PaymentVerificationResultBody
            {
                Status = paymentVerified,
                Success = paymentVerified,
                PaymentVerified = paymentVerified,
                PaymentHistoryId = data.PaymentHistoryID,
                PaymentId = data.PaymentID,
                Purpose = data.Purpose,
                ProfileType = data.ProfileType,
                BookingIds = data.BookingIDs,
                TransactionCode = transactionCode,
                ResultPath = GetPaymentResultPath(data.Purpose, data.ProfileType),
                ErrorMessage = paymentVerified ? null : errorMessage
            };

            if (browserCallback)
            {
                try { return Redirect(await BuildPaymentCallbackUrl(response)); }
                catch { return Ok(response); }
            }

            return Ok(response);
        }

        private static string? GetPaymentResultPath(string purpose, string? profileType)
        {
            if (!purpose.Equals(PaymentPurposes.Subscription, StringComparison.OrdinalIgnoreCase))
                return null;
            return profileType?.Equals("Workshop", StringComparison.OrdinalIgnoreCase) == true
                ? "/workshop/billing/payments/result"
                : profileType?.Equals("Worker", StringComparison.OrdinalIgnoreCase) == true
                    ? "/worker/billing/payments/result"
                    : null;
        }

        private async Task<string> BuildPaymentCallbackUrl(PaymentVerificationResultBody response)
        {
            var frontendCallbackUrlRow = await _settingRep.GetSettingRowAsync(0, "PaymentCallbackUrl");
            var frontendCallbackUrl = frontendCallbackUrlRow.Status && frontendCallbackUrlRow.Result?.IsActive == true
                ? frontendCallbackUrlRow.Result.Value?.Trim()
                : null;
            if (string.IsNullOrWhiteSpace(frontendCallbackUrl))
                throw new InvalidOperationException("مسیر بازگشت به برنامه تنظیم نشده یا غیرفعال است");

            if (!Uri.TryCreate(frontendCallbackUrl, UriKind.Absolute, out var callbackUri) ||
                (callbackUri.Scheme != Uri.UriSchemeHttps && callbackUri.Scheme != Uri.UriSchemeHttp))
                throw new InvalidOperationException("مسیر بازگشت به برنامه نامعتبر است");
            var query = new List<string>
            {
                $"status={Uri.EscapeDataString(response.Status ? "true" : "false")}",
                $"success={Uri.EscapeDataString(response.Status ? "true" : "false")}",
                $"paymentVerified={Uri.EscapeDataString(response.PaymentVerified ? "true" : "false")}",
                $"paymentHistoryId={response.PaymentHistoryId}",
                $"paymentId={response.PaymentId}",
                $"purpose={Uri.EscapeDataString(response.Purpose ?? "")}",
                $"profileType={Uri.EscapeDataString(response.ProfileType ?? "")}",
                $"bookingIds={Uri.EscapeDataString(string.Join(",", response.BookingIds))}",
                $"resultPath={Uri.EscapeDataString(response.ResultPath ?? "")}"
            };
            if (!string.IsNullOrWhiteSpace(response.ErrorMessage))
                query.Add($"errorMessage={Uri.EscapeDataString(response.ErrorMessage)}");
            var separator = string.IsNullOrEmpty(callbackUri.Query) ? "?" : "&";
            return $"{frontendCallbackUrl}{separator}{string.Join("&", query)}";
        }


        #endregion
    }
}
