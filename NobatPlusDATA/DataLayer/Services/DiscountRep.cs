using Domain;
using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.DataLayer.Repositories;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using static NobatPlusDATA.Tools.DbTools;

namespace NobatPlusDATA.DataLayer.Services
{
    public class DiscountRep : IDiscountRep
    {

        private NobatPlusContext _context;
        public DiscountRep(NobatPlusContext context)
        {
            _context = context;
        }

        public async Task<BitResultObject> AddDiscountAsync(Discount Discount)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                ValidateDateMode(Discount);
                await _context.Discounts.AddAsync(Discount);
                await _context.SaveChangesAsync();
                result.ID = Discount.ID;
                _context.Entry(Discount).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
           
        }

        public async Task<BitResultObject> EditDiscountAsync(Discount Discount)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                ValidateDateMode(Discount);
                if (Discount.DiscountAssignments != null)
                {
                    var oldAssignments = await _context.DiscountAssignments
                        .Where(x => x.DiscountId == Discount.ID)
                        .ToListAsync();
                    if (oldAssignments.Any())
                    {
                        _context.DiscountAssignments.RemoveRange(oldAssignments);
                    }
                    foreach (var item in Discount.DiscountAssignments)
                    {
                        item.DiscountId = Discount.ID;
                    }
                }

                if (Discount.CustomerDiscounts != null)
                {
                    var oldCustomerDiscounts = await _context.CustomerDiscounts
                        .Where(x => x.DiscountId == Discount.ID)
                        .ToListAsync();
                    if (oldCustomerDiscounts.Any())
                    {
                        _context.CustomerDiscounts.RemoveRange(oldCustomerDiscounts);
                    }
                    foreach (var item in Discount.CustomerDiscounts)
                    {
                        item.DiscountId = Discount.ID;
                    }
                }

                if (Discount.ServiceDiscounts != null)
                {
                    var oldServiceDiscounts = await _context.ServiceDiscounts
                        .Where(x => x.DiscountId == Discount.ID)
                        .ToListAsync();
                    if (oldServiceDiscounts.Any())
                    {
                        _context.ServiceDiscounts.RemoveRange(oldServiceDiscounts);
                    }
                    foreach (var item in Discount.ServiceDiscounts)
                    {
                        item.DiscountId = Discount.ID;
                    }
                }

                _context.Discounts.Update(Discount);
                await _context.SaveChangesAsync();
                result.ID = Discount.ID;
                _context.Entry(Discount).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
           
        }

        private static void ValidateDateMode(Discount discount)
        {
            if (!Enum.IsDefined(discount.DiscountDateMode))
                throw new ArgumentException("DiscountDateMode must be Payment or Booking.");

            var start = discount.DiscountDateMode == DiscountDateMode.Booking ? discount.StartDate.Date : discount.StartDate;
            var end = discount.DiscountDateMode == DiscountDateMode.Booking ? discount.EndDate.Date : discount.EndDate;
            if (start > end)
                throw new ArgumentException("Discount start date cannot be after its end date.");
        }

        public async Task<BitResultObject> ExistDiscountAsync(string existType, string keyValue)
        {
            BitResultObject result = new BitResultObject();

            long discountId = 0;
            try
            {
                switch (existType.ToLower().Trim())
                {
                    case "id":
                    default:
                        {
                            var theDiscount = await _context.Discounts.AsNoTracking().FirstOrDefaultAsync(x => x.ID == long.Parse(keyValue)) ?? new Discount();
                            discountId = theDiscount.ID;
                            break;
                        }
                    case "validatecode":
                        {
                            var currentDate = DateTime.Now.ToShamsi();
                            var theDiscount = await _context.Discounts.AsNoTracking().FirstOrDefaultAsync(x =>
                                x.DiscountCode.ToLower() == keyValue.ToLower() &&
                                ((x.DiscountDateMode == DiscountDateMode.Booking && x.IsActive) ||
                                 (x.DiscountDateMode == DiscountDateMode.Payment && x.StartDate <= currentDate && x.EndDate >= currentDate))) ?? new Discount();
                            discountId = theDiscount.ID;
                            break;
                        }

                }
                result.ID = discountId;
                result.Status = discountId > 0;

            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
        }

        public async Task<ListResultObject<Discount>> GetAllDiscountsAsync(
      DiscountType discountType = DiscountType.All,
      long AdminId = 0,
      long WorkerId = 0,
      long CustomerId = 0,
      long ServiceManagementId = 0,
      int pageIndex = 1,
      int pageSize = 20,
      string searchText = "",
      string sortQuery = "")
        {
            ListResultObject<Discount> results = new ListResultObject<Discount>();

            try
            {
                // ایجاد کوئری پایه
                IQueryable<Discount> query = _context.Discounts
                    .AsNoTracking();

                // فیلتر بر اساس نوع تخفیف
                switch (discountType)
                {
                    case DiscountType.Admin:

                        query = query.Where(x =>
                            x.DiscountAssignments.Any(a =>
                                a.AdminId == AdminId));

                        break;

                    case DiscountType.Customer:

                        query = query.Where(x =>
                            x.CustomerDiscounts.Any(a =>
                                a.CustomerId == CustomerId));

                        break;

                    case DiscountType.Worker:

                        query = query.Where(x =>
                            x.DiscountAssignments.Any(a =>
                                a.WorkerId == WorkerId));

                        break;

                    case DiscountType.WorkerCustomer:

                        query = query.Where(x =>
                            x.CustomerDiscounts.Any(a =>
                                a.WorkerId == WorkerId &&
                                a.CustomerId == CustomerId));

                        break;

                    case DiscountType.Service:

                        query = query.Where(x =>
                            x.ServiceDiscounts.Any(a =>
                                a.ServiceManagementId == ServiceManagementId));

                        break;

                    case DiscountType.AdminService:

                        query = query.Where(x =>
                            x.ServiceDiscounts.Any(a =>
                                a.AdminId == AdminId &&
                                a.ServiceManagementId == ServiceManagementId));

                        break;

                    case DiscountType.WorkerService:

                        query = query.Where(x =>
                            x.ServiceDiscounts.Any(a =>
                                a.WorkerId == WorkerId &&
                                a.ServiceManagementId == ServiceManagementId));

                        break;

                    case DiscountType.All:
                    default:

                        break;
                }

                // اعمال جستجو در صورت وجود عبارت جستجو
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    searchText = searchText.Trim();

                    query = query.Where(x =>

                        (!string.IsNullOrEmpty(x.DiscountCode) &&
                         x.DiscountCode.Contains(searchText)) ||

                        (!string.IsNullOrEmpty(x.DiscountAmount.ToString()) &&
                         x.DiscountAmount.ToString().Contains(searchText)) ||

                        (!string.IsNullOrEmpty(x.Description) &&
                         x.Description.Contains(searchText)) ||

                        (!string.IsNullOrEmpty(x.StartDate.ToString()) &&
                         x.StartDate.ToString().Contains(searchText)) ||

                        (!string.IsNullOrEmpty(x.EndDate.ToString()) &&
                         x.EndDate.ToString().Contains(searchText)) ||

                        (x.CreateDate.HasValue &&
                         x.CreateDate.Value.ToString().Contains(searchText)) ||

                        (x.UpdateDate.HasValue &&
                         x.UpdateDate.Value.ToString().Contains(searchText))
                    );
                }

                // محاسبه تعداد کل رکوردها
                results.TotalCount = await query.CountAsync();

                // محاسبه تعداد صفحات
                results.PageCount = DbTools.GetPageCount(
                    results.TotalCount,
                    pageSize);

                // بارگذاری روابط و دریافت اطلاعات صفحه موردنظر
                results.Results = await query
                    .Include(x => x.DiscountAssignments)
                    .Include(x => x.CustomerDiscounts)
                    .Include(x => x.ServiceDiscounts)
                    .OrderByDescending(x => x.CreateDate)
                    .SortBy(sortQuery)
                    .ToPaging(pageIndex, pageSize)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                results.Status = false;
                results.ErrorMessage =
                    $"{ex.Message} - {ex.InnerException?.Message}";
            }

            return results;
        }

        public async Task<RowResultObject<Discount>> GetDiscountByIdAsync(long DiscountId)
        {
            RowResultObject<Discount> result = new RowResultObject<Discount>();
            try
            {
                result.Result = await _context.Discounts
                .Include(x => x.DiscountAssignments)
                .Include(x => x.CustomerDiscounts)
                .Include(x => x.ServiceDiscounts)
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.ID == DiscountId);
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }

        public async Task<BitResultObject> RemoveDiscountAsync(Discount Discount)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                _context.Discounts.Remove(Discount);
                await _context.SaveChangesAsync();
                result.ID = Discount.ID;
                _context.Entry(Discount).State = EntityState.Detached;
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
           
        }

        public async Task<BitResultObject> RemoveDiscountAsync(long DiscountId)
        {
            BitResultObject result = new BitResultObject();
            try
            {
                var Discount = await GetDiscountByIdAsync(DiscountId);
                result = await RemoveDiscountAsync(Discount.Result);
            }
            catch (Exception ex)
            {
                result.Status = false;
                result.ErrorMessage = $"{ex.Message} - {ex.InnerException?.Message}";
            }
            return result;
            
        }
    }
}
