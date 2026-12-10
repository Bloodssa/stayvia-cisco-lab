namespace Stayvia.IntegrationTests.Fixtures;

[CollectionDefinition("Database")]
public sealed class DatabaseCollection : ICollectionFixture<SqlServerTestDatabaseFixture>
{
}

