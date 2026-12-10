using db1.Entities;
using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Repositories.Implementation;
using db1.Services.Implementation;
using Stayvia.IntegrationTests.Fixtures;

namespace Stayvia.IntegrationTests.Workflows;

[Collection("Database")]
public sealed class ReservationBillingIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerTestDatabaseFixture _db;

    public ReservationBillingIntegrationTests(SqlServerTestDatabaseFixture db)
    {
        _db = db;
    }

    public Task InitializeAsync() => _db.ResetDataAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task WalkInBookingToPaymentAndBilling_FullWorkflow_PersistsAndComputesExactBalances()
    {
        // Arrange
        var today = new DateOnly(2026, 7, 1); // Wednesday
        var clock = new FixedIntegrationTimeProvider(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero));
        var adminUser = IntegrationCurrentUser.As(UserRoles.Admin, userId: 999, username: "admin");

        var userRepo = new UserRepository(_db.ConnectionFactory);
        var roomTypeRepo = new RoomTypeRepository(_db.ConnectionFactory);
        var roomRepo = new RoomRepository(_db.ConnectionFactory);
        var seasonalRepo = new SeasonalRateRepository(_db.ConnectionFactory);
        var serviceRepo = new HotelServiceRepository(_db.ConnectionFactory);
        var stayRepo = new StayRepository(_db.ConnectionFactory);
        var lineRepo = new ReservationServiceLineRepository(_db.ConnectionFactory);
        var paymentRepo = new PaymentRepository(_db.ConnectionFactory);
        var reservationRepo = new ReservationRepository(_db.ConnectionFactory);

        var authSvc = new AuthService(userRepo, new PasswordHasher());
        var roomTypeSvc = new RoomTypeService(roomTypeRepo, adminUser);
        var pricingSvc = new PricingService(roomTypeRepo, seasonalRepo, serviceRepo, clock);
        var staySvc = new StayService(
            _db.ConnectionFactory, stayRepo, roomRepo, roomTypeRepo, serviceRepo,
            lineRepo, paymentRepo, userRepo, pricingSvc, adminUser, clock);
        var paymentSvc = new PaymentService(paymentRepo, reservationRepo, stayRepo, adminUser, clock);

        // Seed guest, room type, room, and add-on service through real services/repos
        var guestRes = await authSvc.RegisterGuestAsync(new RegisterRequest(
            "Maria", "Santos", "mariasantos", "maria@stayvia.test", "09171112222",
            new AddressInput { Street = "123 Ayala", City = "Makati", Country = "Philippines" },
            "Password123!"));
        Assert.True(guestRes.Success, guestRes.Error);
        long guestId = guestRes.Value!.UserId;

        var rtRes = await roomTypeSvc.CreateAsync(new SaveRoomTypeRequest("Executive", 2000m, 2500m, 2, "City view"));
        Assert.True(rtRes.Success, rtRes.Error);
        long roomTypeId = rtRes.Value!.RoomTypeId;

        long roomId = await roomRepo.CreateAsync(new Room
        {
            RoomTypeId = roomTypeId,
            RoomNumber = "301",
            FloorNumber = 3,
            Status = RoomStatuses.Vacant
        }, []);

        long breakfastId = await serviceRepo.CreateAsync(new Service { Name = "Breakfast", Price = 300m });

        // Act 1: Create walk-in reservation for Wed Jul 1 -> Fri Jul 3 (2 weekday nights: 2000 + 2000 = 4000) + 2 Breakfast (600) = 4600, deposit 1000
        var walkInRes = await staySvc.CreateWalkInAsync(new StaffReservationRequest(
            GuestUserId: guestId,
            RoomId: roomId,
            CheckInDate: today,
            CheckOutDate: today.AddDays(2),
            NumGuests: 2,
            Notes: "Late arrival",
            AddOns: [(breakfastId, 2)],
            InitialPaymentType: PaymentTypes.Deposit,
            InitialPaymentMethod: PaymentMethods.Cash,
            InitialPaymentAmount: 1000m));

        Assert.True(walkInRes.Success, walkInRes.Error);
        long reservationId = walkInRes.Value;

        // Act 2: Attempt overlapping reservation on same room -> must fail
        var overlapRes = await staySvc.CreateWalkInAsync(new StaffReservationRequest(
            GuestUserId: guestId,
            RoomId: roomId,
            CheckInDate: today,
            CheckOutDate: today.AddDays(1),
            NumGuests: 1,
            Notes: null,
            AddOns: []));
        Assert.False(overlapRes.Success);
        Assert.Contains("no longer available", overlapRes.Error);

        // Act 3: Record final payment for remaining balance (3600)
        var payRes = await paymentSvc.RecordAsync(reservationId, PaymentTypes.Final, PaymentMethods.Card, 3600m, today);
        Assert.True(payRes.Success, payRes.Error);

        // Act 4: Load full bill
        var billRes = await staySvc.GetBillAsync(reservationId);

        // Assert
        Assert.True(billRes.Success, billRes.Error);
        Assert.Equal(4000m, billRes.Value!.RoomCharges);
        Assert.Equal(600m, billRes.Value.ApprovedAddOns);
        Assert.Equal(4600m, billRes.Value.GrandTotal);
        Assert.Equal(4600m, billRes.Value.TotalPaid);
        Assert.Equal(0m, billRes.Value.Balance);
        Assert.Equal(2, billRes.Value.Payments.Count);
    }
}

