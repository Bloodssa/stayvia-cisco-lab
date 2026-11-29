using db1.Data;
using db1.Repositories.Implementation;
using db1.Repositories.Interfaces;
using db1.Services.Implementation;
using db1.Services.Interfaces;
using Stayvia.Core.Security;
using Stayvia.Core.Services.Implementation;
using db1.Helpers;
using stayv.Security;

namespace stayv.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddStayviaServices(this IServiceCollection services, IConfiguration config)
        {
            string connectionString = config.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Missing ConnectionStrings:Default in appsettings.json.");
            string imageFolder = config["RoomImages:Folder"]
                ?? throw new InvalidOperationException("Missing RoomImages:Folder in appsettings.json.");

            // infrastructure
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));
            services.AddSingleton<IPasswordHasher, PasswordHasher>();
            services.AddSingleton<IRoomImageStorage>(new RoomImageStorage(imageFolder));

            // per-visitor user (NOT a singleton)
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUser, BlazorCurrentUser>();

            // repositories
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IRoomTypeRepository, RoomTypeRepository>();
            services.AddScoped<IRoomImageRepository, RoomImageRepository>();
            services.AddScoped<IRoomRepository, RoomRepository>();
            services.AddScoped<ISeasonalRateRepository, SeasonalRateRepository>();
            services.AddScoped<IHotelServiceRepository, HotelServiceRepository>();
            services.AddTransient<IServiceCatalogRepository, ServiceCatalogRepository>();
            services.AddTransient<IReservationRepository, ReservationRepository>();
            services.AddScoped<IStayRepository, StayRepository>();
            services.AddScoped<IReservationServiceLineRepository, ReservationServiceLineRepository>();
            services.AddScoped<IPaymentRepository, PaymentRepository>();
            services.AddScoped<IReportRepository, ReportRepository>();

            // services
            services.AddTransient<IAuthService, AuthService>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IRoomTypeService, RoomTypeService>();
            services.AddScoped<IRoomService, RoomService>();
            services.AddScoped<ISeasonalRateService, SeasonalRateService>();
            services.AddScoped<IHotelServiceService, HotelServiceService>();
            services.AddScoped<IPricingService, PricingService>();
            services.AddScoped<IStayService, StayService>();
            services.AddScoped<IServiceRequestService, ServiceRequestService>();
            services.AddScoped<stayv.Services.RoomImageStorage>();
            services.AddTransient<IReservationService, ReservationService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddTransient<IServiceCatalogService, ServiceCatalogService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<IGuestPortalService, GuestPortalService>();
            services.AddScoped<IAccountService, AccountService>();
            services.AddScoped<stayv.Services.ReportExportService>();

            return services;
        }
    }
}