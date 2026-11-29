using db1.Entities;
using db1.Entities.Dto;
using db1.Repositories.Interfaces;
using db1.Services.Interfaces;

namespace db1.Services.Implementation
{
    public class PricingService : IPricingService
    {
        public static readonly DayOfWeek[] WeekendNights = [DayOfWeek.Friday, DayOfWeek.Saturday];

        private readonly IRoomTypeRepository _roomTypeRepo;
        private readonly ISeasonalRateRepository _seasonalRepo;
        private readonly IHotelServiceRepository _serviceRepo;
        private readonly TimeProvider _timeProvider;

        public PricingService(
            IRoomTypeRepository roomTypeRepo,
            ISeasonalRateRepository seasonalRepo,
            IHotelServiceRepository serviceRepo,
            TimeProvider timeProvider)
        {
            _roomTypeRepo = roomTypeRepo;
            _seasonalRepo = seasonalRepo;
            _serviceRepo = serviceRepo;
            _timeProvider = timeProvider;
        }

        public bool IsWeekend(DateOnly date)
            => Array.IndexOf(WeekendNights, date.DayOfWeek) >= 0;

        public (decimal Rate, string Kind, string? SeasonName) NightlyRate(
            RoomType roomType,
            DateOnly date,
            IEnumerable<SeasonalRate> seasonalRates)
        {
            bool weekend = IsWeekend(date);
            decimal baseRate = weekend ? roomType.BaseWeekEndRate : roomType.BaseWeekDayRate;
            string baseKind = weekend ? "Weekend" : "Weekday";

            var season = seasonalRates
                .Where(s => s.RoomTypeId == roomType.RoomTypeId && s.StartDate <= date && date <= s.EndDate)
                .OrderByDescending(s => s.RateMultiplier)
                .FirstOrDefault();

            if (season is null)
                return (baseRate, baseKind, null);

            decimal adjusted = Math.Round(baseRate * season.RateMultiplier, 2, MidpointRounding.AwayFromZero);
            return (adjusted, $"{baseKind} · {season.Name} (×{season.RateMultiplier:0.00})", season.Name);
        }

        public decimal LowestCurrentRate(RoomType roomType, IEnumerable<SeasonalRate> seasonalRates, DateOnly today)
        {
            var seasons = seasonalRates as IReadOnlyList<SeasonalRate> ?? seasonalRates.ToList();
            var (weekday, _, _) = NightlyRate(roomType, NextWeekday(today), seasons);
            var (weekend, _, _) = NightlyRate(roomType, NextWeekend(today), seasons);
            return Math.Min(weekday, weekend);
        }

        public async Task<ServiceResult<decimal>> LowestCurrentRateAsync(long roomTypeId)
        {
            if (roomTypeId <= 0)
                return ServiceResult<decimal>.Fail("Room type not found.");

            try
            {
                var roomType = await _roomTypeRepo.GetByIdAsync(roomTypeId);
                if (roomType is null)
                    return ServiceResult<decimal>.Fail("Room type not found.");

                var today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
                var seasons = await _seasonalRepo.GetActiveForRangeAsync(today, today.AddDays(7));
                return ServiceResult<decimal>.Ok(LowestCurrentRate(roomType, seasons, today));
            }
            catch
            {
                return ServiceResult<decimal>.Fail("Unable to calculate rates right now.");
            }
        }

        public async Task<ServiceResult<StayQuote>> QuoteAsync(
            long roomTypeId,
            DateOnly checkIn,
            DateOnly checkOut,
            IEnumerable<(long serviceId, int qty)>? services = null)
        {
            if (roomTypeId <= 0)
                return ServiceResult<StayQuote>.Fail("Room type not found.");

            try
            {
                var roomType = await _roomTypeRepo.GetByIdAsync(roomTypeId);
                if (roomType is null)
                    return ServiceResult<StayQuote>.Fail("Room type not found.");

                int nightsCount = Math.Max(1, checkOut.DayNumber - checkIn.DayNumber);
                var lastNight = checkIn.AddDays(nightsCount - 1);
                var seasons = await _seasonalRepo.GetActiveForRangeAsync(checkIn, lastNight);

                var nights = new List<NightlyQuote>(nightsCount);
                string? seasonName = null;

                for (int i = 0; i < nightsCount; i++)
                {
                    var date = checkIn.AddDays(i);
                    var (rate, kind, sName) = NightlyRate(roomType, date, seasons);
                    if (sName is not null) seasonName ??= sName;
                    nights.Add(new NightlyQuote(date, kind, sName, rate));
                }

                decimal roomSubtotal = nights.Sum(n => n.Rate);
                decimal servicesSubtotal = 0m;

                if (services is not null)
                {
                    var requested = services.Where(s => s.serviceId > 0 && s.qty > 0).ToList();
                    if (requested.Count > 0)
                    {
                        var allServices = (await _serviceRepo.GetAllAsync()).ToDictionary(s => s.ServiceId);
                        foreach (var (svcId, qty) in requested)
                        {
                            if (allServices.TryGetValue(svcId, out var svc))
                            {
                                servicesSubtotal += svc.Price * Math.Max(1, qty);
                            }
                        }
                    }
                }

                return ServiceResult<StayQuote>.Ok(new StayQuote(
                    nights,
                    roomSubtotal,
                    servicesSubtotal,
                    roomSubtotal + servicesSubtotal,
                    seasonName is not null,
                    seasonName));
            }
            catch
            {
                return ServiceResult<StayQuote>.Fail("Unable to calculate stay quote right now.");
            }
        }

        public async Task<ServiceResult<IReadOnlyList<SeasonalRate>>> GetActiveForRangeAsync(DateOnly from, DateOnly to)
        {
            try
            {
                var list = await _seasonalRepo.GetActiveForRangeAsync(from, to);
                return ServiceResult<IReadOnlyList<SeasonalRate>>.Ok(list);
            }
            catch
            {
                return ServiceResult<IReadOnlyList<SeasonalRate>>.Fail("Unable to load seasonal rates right now.");
            }
        }

        private DateOnly NextWeekday(DateOnly start)
        {
            for (int i = 0; i < 7; i++)
            {
                var d = start.AddDays(i);
                if (!IsWeekend(d)) return d;
            }
            return start;
        }

        private DateOnly NextWeekend(DateOnly start)
        {
            for (int i = 0; i < 7; i++)
            {
                var d = start.AddDays(i);
                if (IsWeekend(d)) return d;
            }
            return start;
        }
    }
}

