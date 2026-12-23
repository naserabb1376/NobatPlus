using AutoMapper;
using Domain;
using Domains;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using NobatPlusAPI.Models;
using NobatPlusAPI.Models.Authenticate;
using NobatPlusAPI.Models.Booking;
using NobatPlusAPI.Models.Public;
using NobatPlusAPI.Tools;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.DataLayer.Services;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using NobatPlusDATA.ViewModels;
using SixLabors.ImageSharp.Drawing;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace NobatPlusAPI.Controllers
{
    [Route("Booking")]
    [ApiController]
    [Authorize]
    [Produces("application/json")]

    public class BookingController : ControllerBase
    {
        IBookingRep _BookingRep;
        IBookingServiceRep _BookingServiceRep;
        ICustomerRep _CustomerRep;
        IWorkerRep _WorkerRep;
        ISettingRep _SettingRep;
        IWorkerScheduleBlockRep _WorkerScheduleBlockRep;
        ILogRep _logRep;
        private readonly IMapper _mapper;
        private readonly IBillingRep _billingRep;


        public BookingController(IBookingRep BookingRep,IBookingServiceRep BookingServiceRep,ICustomerRep customerRep,IWorkerRep workerRep,ISettingRep settingRep,ILogRep logRep, IWorkerScheduleBlockRep workerScheduleBlockRep, IMapper mapper, IBillingRep billingRep)
        {
            _BookingRep = BookingRep;
            _BookingServiceRep = BookingServiceRep;
            _CustomerRep = customerRep;
            _WorkerRep = workerRep;
            _SettingRep = settingRep;
            _logRep = logRep;
            _WorkerScheduleBlockRep = workerScheduleBlockRep;
            _mapper = mapper;
            _billingRep = billingRep;
        }

        [HttpPost("GetAllBookings_Base")]
        public async Task<ActionResult<ListResultObject<BookingVM>>> GetAllBookings_Base(GetBookingListRequestBody requestBody)
        {
            var result = new ListResultObject<BookingDTO>();
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }

            result = await _BookingRep.GetAllBookingsAsync(requestBody.ServiceId,requestBody.CustomerId,requestBody.WorkerId,requestBody.CancelState,requestBody.FromDate,requestBody.ToDate, requestBody.PageIndex, requestBody.PageSize, requestBody.SearchText, requestBody.SortQuery, requestBody.Status);
            if (result.Status)
            {
                var resultVM = _mapper.Map<ListResultObject<BookingVM>>(result);
                await PopulateRefundsAsync(resultVM.Results);
                return Ok(resultVM);
            }

            return BadRequest(result);
        }

        [HttpPost("GetAllBookingsAdmin_Base")]
        public async Task<ActionResult<ListResultObject<BookingVM>>> GetAllBookingsAdmin_Base(GetBookingListRequestBody requestBody)
        {
            if (User.GetCurrentRoleId() != (long)DbTools.BaseRole.Admin)
                return Forbid();

            return await GetAllBookings_Base(requestBody);
        }

        [HttpPost("GetPublicBookingSlots")]
        [AllowAnonymous]
        public async Task<ActionResult<ListResultObject<PublicBookingSlotVM>>> GetPublicBookingSlots(GetPublicBookingSlotsRequestBody requestBody)
        {
            if (!ModelState.IsValid)
                return BadRequest(requestBody);

            if (requestBody.WorkerId <= 0)
                return BadRequest("کد خدمات دهنده برای دریافت نوبت‌های اشغال الزامی است.");

            if (requestBody.FromDate == null || requestBody.ToDate == null)
                return BadRequest("بازه تاریخ برای دریافت نوبت‌های اشغال الزامی است.");

            if (requestBody.ToDate < requestBody.FromDate)
                return BadRequest("بازه تاریخ نامعتبر است.");

            if ((requestBody.ToDate.Value - requestBody.FromDate.Value).TotalDays > 31)
                return BadRequest("بازه تاریخ عمومی نمی‌تواند بیشتر از ۳۱ روز باشد.");

            var worker = await _WorkerRep.GetWorkerByIdAsync(requestBody.WorkerId);
            if (!worker.Status || worker.Result == null) return BadRequest("خدمات دهنده یافت نشد.");
            var customerId = User.Identity?.IsAuthenticated == true ? await GetCurrentCustomerIdAsync() : 0;
            var rangeEnd = requestBody.ToDate.Value.TimeOfDay == TimeSpan.Zero
                ? requestBody.ToDate.Value.Date.AddDays(1).AddTicks(-1)
                : requestBody.ToDate.Value;

            if (IsManualScheduleMode(worker.Result.BookingCreationMode))
            {
                var scheduleResult = await _WorkerScheduleBlockRep.GetAllWorkerScheduleBlocksAsync(
                    requestBody.WorkerId, requestBody.FromDate, rangeEnd,
                    requestBody.ServiceId, 0, "available", customerId, requestBody.DiscountId,
                    Math.Max(requestBody.PageIndex, 1), Math.Clamp(requestBody.PageSize <= 0 ? 500 : requestBody.PageSize, 1, 500));
                if (!scheduleResult.Status) return BadRequest(scheduleResult);
                return Ok(new ListResultObject<PublicBookingSlotVM>
                {
                    TotalCount = scheduleResult.TotalCount, PageCount = scheduleResult.PageCount,
                    Results = scheduleResult.Results.Select(x => new PublicBookingSlotVM
                    {
                        WorkerID = x.WorkerID, ScheduleBlockID = x.ID, BookingStartDate = x.StartDateTime, BookingEndDate = x.EndDateTime,
                        TotalDurationMinutes = x.DurationMinutes, TotalBlockMinutes = x.DurationMinutes + Convert.ToInt32(worker.Result.RestTime.TotalMinutes),
                        ServiceIDs = x.ServiceManagementID.HasValue ? new List<long> { x.ServiceManagementID.Value } : new(), Status = x.Status,
                        BookingCreationMode = worker.Result.BookingCreationMode, Title = x.Title, ServicePrice = x.ServicePrice,
                        DiscountPercent = x.DiscountPercent, PriceAfterDiscount = x.PriceAfterDiscount, DepositPercent = x.DepositPercent,
                        WorkerServicePriceVariantID = x.WorkerServicePriceVariantID, BookingTagID = x.BookingTagID,
                        BookingTagTitle = x.BookingTagTitle, BookingTagColor = x.BookingTagColor,
                        OptionValueIDs = x.OptionValueIDs, OptionSummary = x.OptionSummary
                    }).ToList()
                });
            }

            var selections = requestBody.Services.Any()
                ? requestBody.Services
                : requestBody.ServiceId > 0 ? new List<BookingServiceSelectionRequestBody> { new() { ServiceID = requestBody.ServiceId } } : new();
            var result = await _BookingRep.GetAvailableBookingSlotsAsync(requestBody.WorkerId, customerId, requestBody.FromDate.Value, rangeEnd,
                selections.Select(x => new BookingServiceSelectionDTO
                {
                    ServiceID = x.ServiceID,
                    OptionValueIDs = x.OptionValueIDs,
                    WorkerServicePriceVariantID = x.WorkerServicePriceVariantID > 0 ? x.WorkerServicePriceVariantID : null
                }).ToList());
            return result.Status ? Ok(_mapper.Map<ListResultObject<PublicBookingSlotVM>>(result)) : BadRequest(result);
        }

        [HttpGet("GetPublicBookingStats")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPublicBookingStats()
        {
            var result = await _BookingRep.GetAllBookingsAsync(
                cancelState: 2,
                pageIndex: 1,
                pageSize: 1,
                searchText: "",
                sortQuery: "");

            if (!result.Status)
                return BadRequest(new { status = false, errorMessage = result.ErrorMessage });

            return Ok(new
            {
                status = true,
                totalBookingsCount = result.TotalCount
            });
        }


        [HttpPost("GetBookingById_Base")]
        public async Task<ActionResult<RowResultObject<BookingVM>>> GetBookingById_Base(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var result = await _BookingRep.GetBookingByIdAsync(requestBody.ID);
            if (result.Status)
            {
                if (!await CanAccessBookingAsync(result.Result))
                {
                    return Forbid();
                }

                var resultVM = _mapper.Map<RowResultObject<BookingVM>>(result);
                if (resultVM.Result != null) await PopulateRefundsAsync(new[] { resultVM.Result });
                return Ok(resultVM);
            }
            return BadRequest(result);
        }

        [HttpPost("ExistBooking_Base")]
        public async Task<ActionResult<BitResultObject>> ExistBooking_Base(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }
            var result = await _BookingRep.ExistBookingAsync(requestBody.ID);
            if (string.IsNullOrEmpty(result.ErrorMessage))
            {
                return Ok(result);
            }
            return BadRequest(result);
        }

        [HttpPost("AddBooking_Base")]
        public async Task<ActionResult<BitResultObject>> AddBooking_Base(AddEditBookingRequestBody requestBody)
        {
            var result = new BitResultObject();

            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }

            var roleId = User.GetCurrentRoleId();
            var currentWorkerId = await GetCurrentWorkerIdAsync();
            var currentCustomerId = await GetCurrentCustomerIdAsync();

            // A logged-in person may book for themselves through any active
            // worker/workshop profile. Profile ownership is only relevant when
            // the request is made as a staff member, not as a customer.
            if (requestBody.ViewAsCustomer)
            {
                if (currentCustomerId <= 0) return Forbid();
                requestBody.CustomerID = currentCustomerId;
            }
            else if (roleId == (long)DbTools.BaseRole.Customer)
            {
                if (currentCustomerId <= 0) return Forbid();
                requestBody.CustomerID = currentCustomerId;
            }
            else if (roleId == (long)DbTools.BaseRole.Worker || roleId == (long)DbTools.BaseRole.WorkShop)
            {
                if (!await CanAccessWorkerAsync(requestBody.WorkerID)) return Forbid();
            }

            if (currentCustomerId == requestBody.CustomerID && currentWorkerId > 0 && currentWorkerId == requestBody.WorkerID)
            {
                result.Status = false;
                result.ID = 0;
                result.ErrorMessage = "شما امکان ثبت نوبت برای خودتان را ندارید";
                return BadRequest(result);
            }

            Booking Booking = new Booking()
            {
                CreateDate = DateTime.Now.ToShamsi(),
                UpdateDate = DateTime.Now.ToShamsi(),
                BookingDate = requestBody.BookingDate,
                //BookingTime = requestBody.BookingTime,
                CancelReason = requestBody.CancelReason ?? "",
                CustomerID = requestBody.CustomerID,
                IsCancelled = requestBody.IsCancelled,
                Status = requestBody.Status,
                WorkerID = requestBody.WorkerID,
                Description = requestBody.Description,
                ScheduleBlockID = requestBody.ScheduleBlockID,
            };

            Booking.BookingServices = BuildBookingServices(requestBody);

           result = await _BookingRep.AddBookingAsync(Booking);

            if (result.Status)
            {
                if (!requestBody.IsCancelled && requestBody.Status == "4")
                {
                    BackgroundJob.Enqueue<JobManager>(job =>
                        job.ScheduleBookingFollowUpMessages(result.ID));
                }
                else
                {
                    var savedBooking = await _BookingRep.GetBookingByIdAsync(result.ID);
                    ScheduleBookingReminders(result.ID, savedBooking.Result?.BookingStartDate ?? requestBody.BookingDate);
                }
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

      

        [HttpPut("EditBooking_Base")]
        public async Task<ActionResult<BitResultObject>> EditBooking_Base(AddEditBookingRequestBody requestBody)
        {
            var result = new BitResultObject();
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }

            var theRow = await _BookingRep.GetBookingByIdAsync(requestBody.ID);

            var currentRoleId = User.GetCurrentRoleId();


            if (!theRow.Status)
            {
                result.Status = theRow.Status;
                result.ErrorMessage = theRow.ErrorMessage;
            }

            if (!theRow.Status || !await CanAccessBookingAsync(theRow.Result))
            {
                return Forbid();
            }

            if ( currentRoleId != (long)DbTools.BaseRole.Admin)
            {
                requestBody.CustomerID = theRow.Result.CustomerID;
                requestBody.WorkerID = theRow.Result.WorkerID;
            }

            var cancelableBookingHrsRow = await _SettingRep.GetSettingRowAsync(0,"cancelablebookinghours");
            var cancelableBookingHrs = int.Parse(cancelableBookingHrsRow.Result.Value);

            DateTime bookingDateTime = new DateTime(requestBody.BookingDate.Year,requestBody.BookingDate.Month,requestBody.BookingDate.Day,requestBody.BookingTime.Hours,requestBody.BookingTime.Minutes,requestBody.BookingTime.Seconds);
            TimeSpan timeDiff = DateTime.Now.ToShamsi() - bookingDateTime.ToShamsi();

            if (currentRoleId == (long) DbTools.BaseRole.Customer && requestBody.IsCancelled != theRow.Result.IsCancelled && timeDiff.TotalHours >= cancelableBookingHrs )
            {
                result.Status = false;
                result.ID = 0;
                result.ErrorMessage = $"شما امکان لغو نوبت را فقط تا {cancelableBookingHrs} ساعت قبل از زمان رزرو را دارید";
                return BadRequest(result);
            }

            Booking Booking = new Booking()
            {
                ID = requestBody.ID,
                CreateDate = theRow.Result.CreateDate,
                UpdateDate = DateTime.Now.ToShamsi(),
                BookingDate = requestBody.BookingDate,
                //BookingTime = requestBody.BookingTime,
                CancelReason = requestBody.CancelReason ?? "",
                CustomerID = requestBody.CustomerID,
                IsCancelled = requestBody.IsCancelled,
                Status = requestBody.Status,
                WorkerID = requestBody.WorkerID,
                Description = requestBody.Description,
                ScheduleBlockID = requestBody.ScheduleBlockID,
            };

            Booking.BookingServices = BuildBookingServices(requestBody, Booking.ID);

            result = await _BookingRep.EditBookingAsync(Booking);
            if (result.Status)
            {
                var savedBooking = await _BookingRep.GetBookingByIdAsync(result.ID);
                var effectiveBookingDate = savedBooking.Result?.BookingStartDate ?? requestBody.BookingDate;
                if (!requestBody.IsCancelled && requestBody.Status == "1")
                    ScheduleBookingReminders(result.ID, effectiveBookingDate);

                var bookingEvent = GetBookingEvent(
                    theRow.Result.IsCancelled,
                    theRow.Result.Status,
                    theRow.Result.BookingStartDate,
                    requestBody.IsCancelled,
                    requestBody.Status,
                    effectiveBookingDate);
                if (!string.IsNullOrWhiteSpace(bookingEvent))
                {
                    BackgroundJob.Enqueue<JobManager>(job =>
                        job.SendBookingStatusMessage(result.ID, bookingEvent, theRow.Result.BookingStartDate));

                    if (bookingEvent == "completed")
                    {
                        BackgroundJob.Enqueue<JobManager>(job =>
                            job.ScheduleBookingFollowUpMessages(result.ID));
                    }

                    if (bookingEvent == "cancelled" || bookingEvent == "no-show")
                    {
                        BackgroundJob.Enqueue<JobManager>(job =>
                            job.CancelBookingScheduledMessages(result.ID));
                    }
                }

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

        [HttpDelete("DeleteBooking_Base")]
        [RequireRole(4)]
        public async Task<ActionResult<BitResultObject>> DeleteBooking_Base(GetRowRequestBody requestBody)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(requestBody);
            }      
            var result = await _BookingRep.RemoveBookingAsync(requestBody.ID);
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

        private static List<BookingService> BuildBookingServices(AddEditBookingRequestBody requestBody, long bookingId = 0)
        {
            return requestBody.Services
                .Where(x => x.ServiceID > 0)
                .GroupBy(x => x.ServiceID)
                .Select(x => x.First())
                .Select(service => new BookingService
                {
                    BookingID = bookingId,
                    ServiceManagementID = service.ServiceID,
                    WorkerServicePriceVariantID = service.WorkerServicePriceVariantID > 0
                        ? service.WorkerServicePriceVariantID
                        : null,
                    OptionValues = service.OptionValueIDs?
                        .Where(optionValueId => optionValueId > 0)
                        .Distinct()
                        .Select(optionValueId => new BookingServiceOptionValue
                        {
                            BookingID = bookingId,
                            ServiceManagementID = service.ServiceID,
                            ServiceOptionValueID = optionValueId
                        })
                        .ToList() ?? new List<BookingServiceOptionValue>()
                })
                .ToList();
        }

        private async Task<long> GetCurrentCustomerIdAsync()
        {
            var result = await _CustomerRep.ExistCustomerAsync(User.GetCurrentUserId().ToString(), "personid");
            return result.Status ? result.ID : 0;
        }

        private async Task<long> GetCurrentWorkerIdAsync()
        {
            var profileId = User.GetCurrentProfileId();
            if (profileId > 0) return profileId;

            var profiles = await _WorkerRep.GetWorkerProfilesByPersonIdAsync(User.GetCurrentUserId());
            var profileType = User.GetCurrentRoleId() == (long)DbTools.BaseRole.WorkShop ? nameof(DbTools.BaseRole.WorkShop).ToLower() : nameof(DbTools.BaseRole.Worker).ToLower();
            return profiles.Results?.FirstOrDefault(x => x.ProfileType == profileType)?.ID ?? 0;
        }

        private async Task PopulateRefundsAsync(IEnumerable<BookingVM> bookings)
        {
            var rows = bookings.ToList();
            var role = User.GetCurrentRoleId();
            var person = User.GetCurrentUserId();
            var isAdmin = role == (long)DbTools.BaseRole.Admin;
            var isWorkshop = role == (long)DbTools.BaseRole.WorkShop;
            var worker = isWorkshop || role == (long)DbTools.BaseRole.Worker ? await GetCurrentWorkerIdAsync() : 0;
            var provider = worker > 0 ? new PaymentProviderScope(person, worker, isWorkshop) : null;
            var refunds = (await _billingRep.GetBookingRefundSummariesAsync(rows.Select(x => x.ID).ToArray(), 0, person, isAdmin, provider))
                .ToLookup(x => x.BookingID);
            foreach (var row in rows) row.Refunds = refunds[row.ID].ToList();
        }

        private async Task<bool> CanAccessBookingAsync(BookingDTO? booking)
        {
            if (booking == null) return false;

            var roleId = User.GetCurrentRoleId();
            if (roleId == (long)DbTools.BaseRole.Admin)
                return true;

            if (roleId == (long)DbTools.BaseRole.Customer)
            {
                var currentCustomerId = await GetCurrentCustomerIdAsync();
                return currentCustomerId > 0 && booking.CustomerID == currentCustomerId;
            }

            if (roleId == (long)DbTools.BaseRole.Worker)
            {
                if (await CanAccessWorkerAsync(booking.WorkerID))
                    return true;

                var currentCustomerId = await GetCurrentCustomerIdAsync();
                return currentCustomerId > 0 && booking.CustomerID == currentCustomerId;
            }

            if (roleId == (long)DbTools.BaseRole.WorkShop)
                return await CanAccessWorkerAsync(booking.WorkerID);

            return false;
        }

        private async Task<bool> CanAccessWorkerAsync(long workerId)
        {
            if (workerId <= 0) return false;

            var roleId = User.GetCurrentRoleId();
            if (roleId == (long)DbTools.BaseRole.Admin)
                return true;

            var currentWorkerId = await GetCurrentWorkerIdAsync();
            if (currentWorkerId <= 0)
                return false;

            if (roleId == (long)DbTools.BaseRole.Worker)
                return workerId == currentWorkerId;

            if (roleId == (long)DbTools.BaseRole.WorkShop)
            {
                if (workerId == currentWorkerId)
                    return true;

                var target = await _WorkerRep.GetWorkerByIdAsync(workerId);
                return target.Status && target.Result?.WorkerParentID == currentWorkerId;
            }

            return false;
        }

        private static void ScheduleBookingReminders(long bookingId, DateTime bookingDate)
        {
            foreach (var leadHours in new[] { 24, 2 })
            {
                var scheduleAt = bookingDate.AddHours(-leadHours);
                if (scheduleAt <= DateTime.Now)
                    continue;

                BackgroundJob.Schedule<JobManager>(
                    job => job.SendBookingRemindMessage(bookingId, leadHours),
                    scheduleAt);
            }
        }

        private static string GetBookingEvent(
            bool wasCancelled,
            string previousStatus,
            DateTime previousDate,
            bool isCancelled,
            string nextStatus,
            DateTime nextDate)
        {
            if (!wasCancelled && isCancelled)
                return "cancelled";
            if (!isCancelled && previousStatus != nextStatus && nextStatus == "4")
                return "completed";
            if (!isCancelled && previousStatus != nextStatus && nextStatus == "3")
                return "no-show";
            if (!isCancelled && previousDate != nextDate)
                return "rescheduled";

            return string.Empty;
        }

        private static bool IsManualScheduleMode(string? mode) =>
            string.Equals(mode, "manual-schedule", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mode, "manualschedule", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mode, "schedule", StringComparison.OrdinalIgnoreCase);
    }

}
