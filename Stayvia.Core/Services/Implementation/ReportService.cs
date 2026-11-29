using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;
using Stayvia.Core.Security;

namespace db1.Services.Implementation
{
    public class ReportService : IReportService
    {
        private readonly IReportRepository _reportRepo;
        private readonly ICurrentUser _currentUser;

        public ReportService(IReportRepository reportRepo, ICurrentUser currentUser)
        {
            _reportRepo = reportRepo;
            _currentUser = currentUser;
        }

        public async Task<ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>> GetMonthlyRevenueByRoomTypeAsync(DateOnly fromMonth, DateOnly toMonth)
        {
            if (_currentUser.User?.Role != UserRoles.Admin)
                return ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>.Fail("Only administrators can view revenue reports.");

            var start = new DateOnly(fromMonth.Year, fromMonth.Month, 1);
            var end = new DateOnly(toMonth.Year, toMonth.Month, 1);
            if (end < start)
                (start, end) = (end, start);

            try
            {
                var sparse = await _reportRepo.GetMonthlyRevenueByRoomTypeAsync(start, end);
                if (sparse.Count == 0)
                    return ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>.Ok(Array.Empty<MonthlyRoomTypeRevenue>());

                var roomTypes = sparse
                    .Select(r => (r.RoomTypeId, r.RoomTypeName))
                    .Distinct()
                    .OrderBy(r => r.RoomTypeName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var lookup = sparse.ToDictionary(
                    r => (r.Year, r.Month, r.RoomTypeId),
                    r => r.Revenue);

                var filled = new List<MonthlyRoomTypeRevenue>();
                for (var cursor = start; cursor <= end; cursor = cursor.AddMonths(1))
                {
                    foreach (var rt in roomTypes)
                    {
                        lookup.TryGetValue((cursor.Year, cursor.Month, rt.RoomTypeId), out decimal rev);
                        filled.Add(new MonthlyRoomTypeRevenue(
                            cursor.Year,
                            cursor.Month,
                            rt.RoomTypeId,
                            rt.RoomTypeName,
                            rev));
                    }
                }

                return ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>.Ok(filled);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<MonthlyRoomTypeRevenue>>.Fail("Unable to load monthly revenue report right now.");
            }
        }
    }
}

