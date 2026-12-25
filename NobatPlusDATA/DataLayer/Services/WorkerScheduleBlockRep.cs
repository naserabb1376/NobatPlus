using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using System.Data;

namespace NobatPlusDATA.DataLayer.Services
{
    public class WorkerScheduleBlockRep : IWorkerScheduleBlockRep
    {
        private readonly NobatPlusContext _context;

        public WorkerScheduleBlockRep(NobatPlusContext context) => _context = context;

        public async Task<ListResultObject<WorkerScheduleBlockDTO>> GetAllWorkerScheduleBlocksAsync(
            long workerId, DateTime? fromDate = null, DateTime? toDate = null,
            long serviceManagementId = 0, long bookingTagId = 0, string status = "",
            long customerId = 0, long discountId = 0, int pageIndex = 1, int pageSize = 100,
            string searchText = "", string sortQuery = "")
        {
            var result = new ListResultObject<WorkerScheduleBlockDTO>();
            try
            {
                var query = BuildQuery(workerId, fromDate, toDate, serviceManagementId, bookingTagId, status, searchText);
                result.TotalCount = await query.CountAsync();
                result.PageCount = DbTools.GetPageCount(result.TotalCount, pageSize);

                var rows = await query.OrderBy(x => x.StartDateTime)
                    .SortBy(sortQuery).ToPaging(pageIndex, pageSize).ToListAsync();
                result.Results = new List<WorkerScheduleBlockDTO>();
                foreach (var row in rows)
                    result.Results.Add(await MapAsync(row, customerId, discountId));
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
        }

        public async Task<RowResultObject<WorkerScheduleBlockDTO>> GetWorkerScheduleBlockByIdAsync(long id, long customerId = 0, long discountId = 0)
        {
            var result = new RowResultObject<WorkerScheduleBlockDTO>();
            try
            {
                var row = await FullQuery().SingleOrDefaultAsync(x => x.ID == id);
                if (row == null)
                {
                    result.Status = false;
                    result.ErrorMessage = "بازه زمانی یافت نشد.";
                    return result;
                }
                result.Result = await MapAsync(row, customerId, discountId);
            }
            catch (Exception ex) { result.Status = false; result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}"; }
            return result;
        }

        public async Task<BitResultObject> ExistWorkerScheduleBlockAsync(long id)
        {
            var result = new BitResultObject { ID = id };
            try { result.Status = id > 0 && await _context.WorkerScheduleBlocks.AsNoTracking().AnyAsync(x => x.ID == id); }
            catch (Exception ex) { result.Status = false; result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}"; }
            return result;
        }

        public async Task<BitResultObject> AddWorkerScheduleBlocksAsync(List<WorkerScheduleBlock> blocks)
        {
            var result = new BitResultObject();
            try
            {
                if (blocks == null || blocks.Count == 0) return Fail(result, "حداقل یک بازه زمانی باید ارسال شود.");
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var accepted = new List<WorkerScheduleBlock>();
                foreach (var block in blocks.OrderBy(x => x.StartDateTime))
                {
                    var error = await ValidateAsync(block, 0, accepted);
                    if (error != null) return Fail(result, error);
                    accepted.Add(block);
                }
                await _context.WorkerScheduleBlocks.AddRangeAsync(accepted);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = accepted.First().ID;
            }
            catch (Exception ex) { return Fail(result, $"{ex.Message} - {ex.InnerException?.Message}"); }
            return result;
        }

        public async Task<BitResultObject> EditWorkerScheduleBlockAsync(WorkerScheduleBlock block)
        {
            var result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var old = await _context.WorkerScheduleBlocks.SingleOrDefaultAsync(x => x.ID == block.ID);
                if (old == null) return Fail(result, "بازه زمانی یافت نشد.");
                if (await HasActiveBookingAsync(block.ID)) return Fail(result, "بازه رزروشده قابل ویرایش نیست؛ ابتدا نوبت را لغو یا جابه‌جا کنید.");
                var error = await ValidateAsync(block, block.ID);
                if (error != null) return Fail(result, error);

                _context.Entry(old).Property(x => x.RowVersion).OriginalValue = block.RowVersion;
                old.WorkerID = block.WorkerID;
                old.StartDateTime = block.StartDateTime;
                old.EndDateTime = block.EndDateTime;
                old.ServiceManagementID = block.ServiceManagementID;
                old.WorkerServicePriceVariantID = block.WorkerServicePriceVariantID;
                old.BookingTagID = block.BookingTagID;
                old.Title = block.Title;
                old.PriceOverride = block.PriceOverride;
                old.DepositPercentOverride = block.DepositPercentOverride;
                old.IsBookable = block.IsBookable;
                old.IsActive = block.IsActive;
                old.Description = block.Description;
                old.UpdateDate = block.UpdateDate;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = block.ID;
            }
            catch (DbUpdateConcurrencyException) { return Fail(result, "این بازه توسط کاربر دیگری تغییر کرده است؛ اطلاعات را دوباره دریافت کنید."); }
            catch (Exception ex) { return Fail(result, $"{ex.Message} - {ex.InnerException?.Message}"); }
            return result;
        }

        public async Task<BitResultObject> RemoveWorkerScheduleBlockAsync(long id)
        {
            var result = new BitResultObject();
            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var row = await _context.WorkerScheduleBlocks.SingleOrDefaultAsync(x => x.ID == id);
                if (row == null) return Fail(result, "بازه زمانی یافت نشد.");
                if (await HasActiveBookingAsync(id)) return Fail(result, "بازه رزروشده قابل حذف نیست؛ ابتدا نوبت را لغو یا جابه‌جا کنید.");
                _context.WorkerScheduleBlocks.Remove(row);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                result.ID = id;
            }
            catch (Exception ex) { return Fail(result, $"{ex.Message} - {ex.InnerException?.Message}"); }
            return result;
        }

        private IQueryable<WorkerScheduleBlock> BuildQuery(long workerId, DateTime? fromDate, DateTime? toDate, long serviceId, long tagId, string status, string searchText)
        {
            var query = FullQuery();
            if (workerId > 0) query = query.Where(x => x.WorkerID == workerId);
            if (fromDate.HasValue) query = query.Where(x => x.EndDateTime > fromDate.Value);
            if (toDate.HasValue) query = query.Where(x => x.StartDateTime < toDate.Value);
            if (serviceId > 0) query = query.Where(x => x.ServiceManagementID == serviceId);
            if (tagId > 0) query = query.Where(x => x.BookingTagID == tagId);
            if (!string.IsNullOrWhiteSpace(searchText)) query = query.Where(x => x.Title.Contains(searchText) || (x.Description != null && x.Description.Contains(searchText)));

            status = status?.Trim().ToLowerInvariant() ?? "";
            if (status == "available") query = query.Where(x =>
                x.IsActive &&
                x.IsBookable &&
                !x.Bookings.Any(b => !b.IsCancelled && b.Status != "2" && b.Status != "6"));
            else if (status == "reserved") query = query.Where(x =>
                x.Bookings.Any(b => !b.IsCancelled && b.Status != "2" && b.Status != "6"));
            else if (status == "blocked") query = query.Where(x => !x.IsActive || !x.IsBookable);
            return query;
        }

        private IQueryable<WorkerScheduleBlock> FullQuery() => _context.WorkerScheduleBlocks.AsNoTracking()
            .Include(x => x.Worker).ThenInclude(x => x.Person)
            .Include(x => x.ServiceManagement)
            .Include(x => x.BookingTag)
            .Include(x => x.WorkerServicePriceVariant).ThenInclude(x => x.OptionValues).ThenInclude(x => x.ServiceOptionValue).ThenInclude(x => x.ServiceOption)
            .Include(x => x.Bookings);

        private async Task<WorkerScheduleBlockDTO> MapAsync(WorkerScheduleBlock row, long customerId, long discountId)
        {
            var activeBooking = row.Bookings?
                .Where(x => !x.IsCancelled && x.Status != "2" && x.Status != "6")
                .OrderByDescending(x => x.ID)
                .FirstOrDefault();
            var pricing = await ResolvePricingAsync(row);
            var discount = row.ServiceManagementID.HasValue
                ? await GetDiscountPercentAsync(row.WorkerID, row.ServiceManagementID.Value, customerId, discountId)
                : 0;
            var finalPrice = pricing.Price * (1m - discount / 100m);

            return new WorkerScheduleBlockDTO
            {
                ID = row.ID, CreateDate = row.CreateDate, UpdateDate = row.UpdateDate, Description = row.Description, IsActive = row.IsActive,
                WorkerID = row.WorkerID,
                WorkerName = row.Worker?.Person == null ? row.Worker?.WorkerName ?? "" : $"{row.Worker.Person.FirstName} {row.Worker.Person.LastName}".Trim(),
                StartDateTime = row.StartDateTime, EndDateTime = row.EndDateTime,
                DurationMinutes = Math.Max(0, Convert.ToInt32((row.EndDateTime - row.StartDateTime).TotalMinutes)),
                ServiceManagementID = row.ServiceManagementID, ServiceName = row.ServiceManagement?.ServiceName ?? "",
                WorkerServicePriceVariantID = row.WorkerServicePriceVariantID,
                BookingTagID = row.BookingTagID, BookingTagTitle = row.BookingTag?.Title ?? "", BookingTagColor = row.BookingTag?.Color ?? "",
                Title = row.Title, ServicePrice = pricing.Price, DiscountPercent = discount, PriceAfterDiscount = finalPrice,
                DepositPercent = pricing.DepositPercent, IsBookable = row.IsBookable,
                Status = activeBooking != null ? "reserved" : row.IsActive && row.IsBookable ? "available" : "blocked",
                BookingID = activeBooking?.ID,
                RowVersion = Convert.ToBase64String(row.RowVersion ?? Array.Empty<byte>()),
                OptionValueIDs = pricing.OptionValueIDs,
                OptionSummary = pricing.OptionSummary
            };
        }

        private async Task<string?> ValidateAsync(WorkerScheduleBlock block, long excludedId, IReadOnlyCollection<WorkerScheduleBlock>? pending = null)
        {
            block.Title = block.Title?.Trim() ?? "";
            // Variant selection is optional; normalize the common client sentinel (0).
            if (block.WorkerServicePriceVariantID.HasValue && block.WorkerServicePriceVariantID.Value <= 0)
                block.WorkerServicePriceVariantID = null;
            if (block.BookingTagID.HasValue && block.BookingTagID.Value <= 0)
                block.BookingTagID = null;
            if (block.WorkerID <= 0 || !await _context.Workers.AnyAsync(x => x.ID == block.WorkerID)) return "خدمات دهنده معتبر نیست.";
            if (block.EndDateTime <= block.StartDateTime) return "زمان پایان باید بعد از زمان شروع باشد.";
            if (block.StartDateTime < DateTime.Now.ToShamsi()) return "امکان ثبت بازه در زمان گذشته وجود ندارد.";
            if (block.PriceOverride < 0) return "قیمت اختصاصی نمی‌تواند منفی باشد.";
            if (block.DepositPercentOverride is < 0 or > 100) return "درصد بیعانه باید بین صفر تا صد باشد.";

            var worker = await _context.Workers.AsNoTracking().SingleAsync(x => x.ID == block.WorkerID);
            var restMinutes = Math.Max(0, Convert.ToInt32(worker.RestTime.TotalMinutes));
            var workTimes = await _context.WorkTimes.AsNoTracking().Where(x => x.WorkerID == block.WorkerID).ToListAsync();
            if (!workTimes.Any(x => MatchDayOfWeek(x.DayOfWeek, block.StartDateTime.DayOfWeek) && x.WorkStartTime <= block.StartDateTime.TimeOfDay && x.WorkEndTime >= block.EndDateTime.TimeOfDay))
                return "بازه زمانی خارج از ساعت کاری خدمات دهنده است.";

            if (await _context.WorkerPacifics.AsNoTracking().AnyAsync(x => x.WorkerID == block.WorkerID && x.PacificStartDate < block.EndDateTime.AddMinutes(restMinutes) && x.PacificEndDate > block.StartDateTime))
                return "خدمات دهنده در این بازه مرخصی دارد.";

            if (block.ServiceManagementID.HasValue)
            {
                if (!await _context.WorkerServices.AnyAsync(x => x.WorkerID == block.WorkerID && x.ServiceManagementID == block.ServiceManagementID.Value)) return "خدمت برای این خدمات دهنده تعریف نشده است.";
            }
            if (block.WorkerServicePriceVariantID.HasValue)
            {
                var variant = await _context.WorkerServicePriceVariants.AsNoTracking().SingleOrDefaultAsync(x => x.ID == block.WorkerServicePriceVariantID.Value);
                if (variant == null || !variant.IsActive || variant.WorkerID != block.WorkerID) return "قیمت متغیر انتخاب‌شده معتبر نیست.";
                if (block.ServiceManagementID.HasValue && variant.ServiceManagementID != block.ServiceManagementID.Value) return "قیمت متغیر متعلق به خدمت انتخاب‌شده نیست.";
                if (block.BookingTagID.HasValue && variant.BookingTagID != block.BookingTagID) return "برای این خدمت قبلا برچسب ثبت شده است";
                block.ServiceManagementID ??= variant.ServiceManagementID;
                block.BookingTagID ??= variant.BookingTagID;
            }
            if (block.BookingTagID.HasValue && !await _context.BookingTags.AnyAsync(x => x.ID == block.BookingTagID && x.WorkerID == block.WorkerID && x.IsActive)) return "برچسب انتخاب‌شده معتبر نیست.";

            var blockEndWithRest = block.EndDateTime.AddMinutes(restMinutes);
            if (await _context.WorkerScheduleBlocks.AsNoTracking().AnyAsync(x => x.ID != excludedId && x.WorkerID == block.WorkerID && x.IsActive && x.StartDateTime < blockEndWithRest && x.EndDateTime.AddMinutes(restMinutes) > block.StartDateTime))
                return "این بازه با برنامه دستی دیگری یا زمان استراحت آن تداخل دارد.";
            if (pending?.Any(x => x.WorkerID == block.WorkerID && x.StartDateTime < blockEndWithRest && x.EndDateTime.AddMinutes(restMinutes) > block.StartDateTime) == true)
                return "بازه‌های ارسالی با یکدیگر یا زمان استراحت تداخل دارند.";
            return null;
        }

        private async Task<(decimal Price, int DepositPercent, List<long> OptionValueIDs, string OptionSummary)> ResolvePricingAsync(WorkerScheduleBlock row)
        {
            if (row.WorkerServicePriceVariant != null)
            {
                var options = row.WorkerServicePriceVariant.OptionValues?.OrderBy(x => x.ServiceOptionValue.ServiceOption.SortOrder).ThenBy(x => x.ServiceOptionValue.SortOrder).ToList() ?? new();
                return (row.PriceOverride > 0 ? row.PriceOverride.Value : row.WorkerServicePriceVariant.Price,
                    row.DepositPercentOverride > 0 ? row.DepositPercentOverride.Value : row.WorkerServicePriceVariant.DepositPercent,
                    options.Select(x => x.ServiceOptionValueID).ToList(), string.Join("، ", options.Select(x => $"{x.ServiceOptionValue.ServiceOption.OptionName}: {x.ServiceOptionValue.ValueName}")));
            }
            if (row.ServiceManagementID.HasValue)
            {
                var service = await _context.WorkerServices.AsNoTracking().SingleAsync(x => x.WorkerID == row.WorkerID && x.ServiceManagementID == row.ServiceManagementID.Value);
                return (row.PriceOverride > 0 ? row.PriceOverride.Value : service.ServicePrice,
                    row.DepositPercentOverride > 0 ? row.DepositPercentOverride.Value : service.DepositPercent,
                    new List<long>(), "");
            }
            return (row.PriceOverride ?? 0, row.DepositPercentOverride ?? 0, new List<long>(), "");
        }

        private async Task<int> GetDiscountPercentAsync(long workerId, long serviceId, long customerId, long discountId)
        {
            var now = DateTime.Now.ToShamsi();
            var service = from sd in _context.ServiceDiscounts join d in _context.Discounts on sd.DiscountId equals d.ID where sd.ServiceManagementId == serviceId && (sd.WorkerId == null || sd.WorkerId <= 0 || sd.WorkerId == workerId) && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100 && d.StartDate <= now && d.EndDate >= now && ((discountId <= 0 && !d.CodeRequired) || (discountId > 0 && d.ID == discountId)) select d.DiscountAmount;
            var customer = from cd in _context.CustomerDiscounts join d in _context.Discounts on cd.DiscountId equals d.ID where customerId > 0 && cd.CustomerId == customerId && (cd.WorkerId <= 0 || cd.WorkerId == workerId) && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100 && d.StartDate <= now && d.EndDate >= now && ((discountId <= 0 && !d.CodeRequired) || (discountId > 0 && d.ID == discountId)) select d.DiscountAmount;
            var assignment = from da in _context.DiscountAssignments
                             join d in _context.Discounts on da.DiscountId equals d.ID
                             where (da.WorkerId == workerId ||
                                    ((da.WorkerId == null || da.WorkerId <= 0) && da.AdminId != null && da.AdminId > 0))
                                   && !d.ServiceDiscounts.Any()
                                   && !d.CustomerDiscounts.Any()
                                   && d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100
                                   && d.StartDate <= now && d.EndDate >= now
                                   && ((discountId <= 0 && !d.CodeRequired) || (discountId > 0 && d.ID == discountId))
                             select d.DiscountAmount;
            return Math.Clamp(await service.Concat(customer).Concat(assignment).Select(x => (int?)x).MaxAsync() ?? 0, 0, 100);
        }

        private Task<bool> HasActiveBookingAsync(long blockId) =>
            _context.Bookings.AnyAsync(x =>
                x.ScheduleBlockID == blockId &&
                !x.IsCancelled &&
                x.Status != "2" &&
                x.Status != "6");
        private static BitResultObject Fail(BitResultObject result, string message) { result.Status = false; result.ErrorMessage = message; return result; }
        private static bool MatchDayOfWeek(string dayName, DayOfWeek dayOfWeek)
        {
            var value = (dayName ?? "").Replace("ي", "ی").Replace("ك", "ک").Replace("‌", "").Trim();
            return dayOfWeek switch
            {
                DayOfWeek.Saturday => value.Contains("شنبه") && !value.Contains("یک") && !value.Contains("دو") && !value.Contains("سه") && !value.Contains("چهار") && !value.Contains("پنج"),
                DayOfWeek.Sunday => value.Contains("یکشنبه"), DayOfWeek.Monday => value.Contains("دوشنبه"),
                DayOfWeek.Tuesday => value.Contains("سهشنبه") || value.Contains("سه"), DayOfWeek.Wednesday => value.Contains("چهارشنبه") || value.Contains("چهار"),
                DayOfWeek.Thursday => value.Contains("پنجشنبه") || value.Contains("پنج"), DayOfWeek.Friday => value.Contains("جمعه"), _ => false
            };
        }
    }
}
