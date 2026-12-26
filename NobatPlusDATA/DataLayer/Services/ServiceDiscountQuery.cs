using Microsoft.EntityFrameworkCore;
using NobatPlusDATA.Domain;
using System;
using System.Linq;

namespace NobatPlusDATA.DataLayer.Services;

internal static class ServiceDiscountQuery
{
    internal static IQueryable<Discount> Candidates(NobatPlusContext context, long workerId,
        long serviceId, long customerId, long discountId) =>
        context.Discounts.AsNoTracking().Where(d =>
            d.IsActive && d.DiscountAmount >= 1 && d.DiscountAmount <= 100 &&
            (discountId > 0 ? d.ID == discountId : !d.CodeRequired) &&
            (d.ServiceDiscounts.Any(s => s.ServiceManagementId == serviceId &&
                 (s.WorkerId == null || s.WorkerId <= 0 || s.WorkerId == workerId)) ||
             (customerId > 0 && d.CustomerDiscounts.Any(c => c.CustomerId == customerId &&
                 (c.WorkerId <= 0 || c.WorkerId == workerId))) ||
             (!d.ServiceDiscounts.Any() && !d.CustomerDiscounts.Any() &&
                 d.DiscountAssignments.Any(a => a.WorkerId == workerId ||
                     ((a.WorkerId == null || a.WorkerId <= 0) && a.AdminId > 0)))));

    internal static IQueryable<Discount> Applicable(IQueryable<Discount> candidates, DateTime now, DateTime? bookingDate = null)
    {
        var day = bookingDate?.Date;
        if (!day.HasValue)
            return candidates.Where(d => d.DiscountDateMode == DiscountDateMode.Payment && d.StartDate <= now && d.EndDate >= now);

        var bookingDay = day.Value;
        return candidates.Where(d =>
            (d.DiscountDateMode == DiscountDateMode.Payment && d.StartDate <= now && d.EndDate >= now) ||
            (d.DiscountDateMode == DiscountDateMode.Booking && d.StartDate.Date <= bookingDay && d.EndDate.Date >= bookingDay));
    }

    internal static bool AppliesOnBookingDay(Discount discount, DateTime bookingDate) =>
        discount.StartDate.Date <= bookingDate.Date && discount.EndDate.Date >= bookingDate.Date;
}
