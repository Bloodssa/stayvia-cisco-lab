# Stayvia Testing Guide (.NET 10)

## 1. Testing Project Structure

```text
tests/
├── README.md
├── Stayvia.UnitTests/
│   ├── Stayvia.UnitTests.csproj
│   ├── TestDoubles.cs
│   ├── Helpers/
│   │   ├── AddressHelperTests.cs
│   │   ├── PasswordHasherTests.cs
│   │   ├── PhoneNumbersTests.cs
│   │   └── SeasonStatusTests.cs
│   ├── Security/
│   │   └── AuthClaimsTests.cs
│   └── Services/
│       ├── AccountServiceTests.cs
│       ├── AuthServiceTests.cs
│       ├── PaymentServiceTests.cs
│       ├── PricingServiceTests.cs
│       ├── ReportExportServiceTests.cs
│       ├── ReservationServiceTests.cs
│       ├── RoomServiceTests.cs
│       ├── RoomTypeServiceTests.cs
│       ├── SeasonalRateServiceTests.cs
│       ├── ServiceRequestServiceTests.cs
│       └── StayServiceTests.cs
└── Stayvia.IntegrationTests/
    ├── Stayvia.IntegrationTests.csproj
    ├── Fixtures/
    │   ├── DatabaseCollection.cs
    │   ├── IntegrationTestDoubles.cs
    │   └── SqlServerTestDatabaseFixture.cs
    ├── Repositories/
    │   └── UserRepositoryIntegrationTests.cs
    ├── Workflows/
    │   └── ReservationBillingIntegrationTests.cs
    └── Web/
        └── WebApplicationFactoryIntegrationTests.cs
```

---

## 2. Required Packages

Both test projects target `net10.0`.

- **Stayvia.UnitTests**
  - `Microsoft.NET.Test.Sdk` (`17.14.1`)
  - `xunit` (`2.9.3`)
  - `xunit.runner.visualstudio` (`3.1.0`)
  - `Moq` (`4.20.72`)
  - `coverlet.collector` (`6.0.4`)

- **Stayvia.IntegrationTests**
  - `Microsoft.NET.Test.Sdk` (`17.14.1`)
  - `xunit` (`2.9.3`)
  - `xunit.runner.visualstudio` (`3.1.0`)
  - `Microsoft.AspNetCore.Mvc.Testing` (`10.0.16`)
  - `coverlet.collector` (`6.0.4`)

---

## 3. Running Unit Tests

Unit tests use Moq and in-memory test doubles (`FakeCurrentUser`, `FixedTimeProvider`) and do not require SQL Server.

```powershell
dotnet test tests/Stayvia.UnitTests/Stayvia.UnitTests.csproj
```

---

## 4. Running Integration Tests

Integration tests run against a real, isolated SQL Server database and an in-memory ASP.NET Core `WebApplicationFactory<Program>` test server.

```powershell
dotnet test tests/Stayvia.IntegrationTests/Stayvia.IntegrationTests.csproj
```

Or run the entire solution test suite:

```powershell
dotnet test
```

---

## 5. Configuring the Isolated Test Database

**Safety Guarantee:** Integration tests never use `stayv/appsettings.json`'s `ConnectionStrings:Default` (`db1`) and explicitly reject any connection string targeting `Database=db1`.

### Option A: Automatic LocalDB Provisioning (Default)
If `STAYVIA_TEST_CONNECTION_STRING` is not set, `SqlServerTestDatabaseFixture` automatically:
1. Connects to `(localdb)\MSSQLLocalDB` (`master`).
2. Creates a disposable database named `Stayvia_Test_<guid>`.
3. Creates all 10 Stayvia tables (`users`, `addresses`, `room_types`, `rooms`, `room_images`, `seasonal_rates`, `services`, `reservations`, `payments`, `reservation_services`) with their constraints and foreign keys.
4. Resets table data between tests and drops the disposable database on teardown.

### Option B: Custom Isolated SQL Server / Docker Connection String
Set `STAYVIA_TEST_CONNECTION_STRING` before running `dotnet test`:

```powershell
$env:STAYVIA_TEST_CONNECTION_STRING = "Server=localhost,1433;Database=Stayvia_Test;User Id=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True;"
dotnet test tests/Stayvia.IntegrationTests/Stayvia.IntegrationTests.csproj
```

---

## 6. Running with Docker / SQL Server Container

Docker is not required when SQL Server LocalDB (`MSSQLLocalDB`) is available. If you prefer running SQL Server in Docker:

```powershell
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=YourStrong!Passw0rd" -p 1433:1433 --name stayvia-test-sql -d mcr.microsoft.com/mssql/server:2022-latest
$env:STAYVIA_TEST_CONNECTION_STRING = "Server=localhost,1433;Database=Stayvia_Test;User Id=sa;Password=YourStrong!Passw0rd;TrustServerCertificate=True;"
dotnet test tests/Stayvia.IntegrationTests/Stayvia.IntegrationTests.csproj
```

Ensure the `Stayvia_Test` database exists on the container before running, or grant `CREATE DATABASE` permission.

---

## 7. Generating a Code Coverage Report

Collect coverage with Coverlet:

```powershell
dotnet test --collect:"XPlat Code Coverage"
```

This writes `coverage.cobertura.xml` under each test project's `TestResults/<guid>/` folder. To generate an HTML report with `reportgenerator`:

```powershell
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"tests/**/TestResults/**/coverage.cobertura.xml" -targetdir:"tests/CoverageReport" -reporttypes:Html
```

---

## 8. Troubleshooting Common Errors

- **Unable to provision isolated SQL Server test database on `(localdb)\MSSQLLocalDB`**
  - Verify LocalDB is installed and started: `sqllocaldb start MSSQLLocalDB`
  - Or set `STAYVIA_TEST_CONNECTION_STRING` to a dedicated SQL Server test database.
- **File lock error (`stayv.exe` / `Stayvia.Core.dll` in use)**
  - Stop any running `stayv` web app instance before running `dotnet test`.
- **`STAYVIA_TEST_CONNECTION_STRING must not target the 'db1' database`**
  - Use a dedicated test database name (e.g., `Stayvia_Test`) instead of `db1`.
- **NuGet restore fails offline**
  - Run `dotnet restore` with network access once, then use `--no-restore` for subsequent test runs.

