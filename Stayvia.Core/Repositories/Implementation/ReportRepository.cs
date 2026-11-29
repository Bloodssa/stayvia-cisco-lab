using System.Data;
using db1.Data;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace db1.Repositories.Implementation
{
    public class ReportRepository : IReportRepository
    {
        private readonly ISqlConnectionFactory _factory;

        public ReportRepository(ISqlConnectionFactory factory) => _factory = factory;

        public async Task<IReadOnlyList<MonthlyRoomTypeRevenue>> GetMonthlyRevenueByRoomTypeAsync(DateOnly fromMonth, DateOnly toMonth)
        {
            var fromStart = new DateOnly(fromMonth.Year, fromMonth.Month, 1);
            var toExclusive = new DateOnly(toMonth.Year, toMonth.Month, 1).AddMonths(1);

            const string sql = @"
                SELECT
                    YEAR(p.payment_date) AS [year],
                    MONTH(p.payment_date) AS [month],
                    rt.room_type_id,
                    rt.[name] AS room_type_name,
                    SUM(p.amount_paid) AS revenue
                FROM payments p
                INNER JOIN reservations r ON r.reservation_id = p.reservation_id
                INNER JOIN rooms rm ON rm.room_id = r.room_id
                INNER JOIN room_types rt ON rt.room_type_id = rm.room_type_id
                WHERE p.payment_date >= @fromStart
                  AND p.payment_date < @toExclusive
                GROUP BY YEAR(p.payment_date), MONTH(p.payment_date), rt.room_type_id, rt.[name]
                ORDER BY [year] ASC, [month] ASC, rt.[name] ASC;";

            await using var conn = await _factory.CreateAndOpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.Add("@fromStart", SqlDbType.DateTime2).Value = fromStart.ToDateTime(TimeOnly.MinValue);
            cmd.Parameters.Add("@toExclusive", SqlDbType.DateTime2).Value = toExclusive.ToDateTime(TimeOnly.MinValue);

            var list = new List<MonthlyRoomTypeRevenue>();
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new MonthlyRoomTypeRevenue(
                    Year: reader.GetInt32(0),
                    Month: reader.GetInt32(1),
                    RoomTypeId: reader.GetInt64(2),
                    RoomTypeName: reader.GetString(3),
                    Revenue: reader.GetDecimal(4)));
            }
            return list;
        }
    }
}

