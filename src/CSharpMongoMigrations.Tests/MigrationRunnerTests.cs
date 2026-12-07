using System;
using MongoDB.Driver;
using System.Threading;
using Moq;
using Xunit;

namespace CSharpMongoMigrations.Tests
{
    public class MigrationRunnerTests
    {
        [Fact]
        public void ShouldRejectNullDatabase()
        {
            var exception = Assert.Throws<ArgumentNullException>(() =>
                new MigrationRunner((IMongoDatabase)null, typeof(MigrationRunnerTests).Assembly));
            Assert.Equal("database", exception.ParamName);
        }

        [Fact]
        public void ShouldRejectNullClient()
        {
            var exception = Assert.Throws<ArgumentNullException>(() =>
                new MigrationRunner((IMongoClient)null, "test", typeof(MigrationRunnerTests).Assembly));
            Assert.Equal("client", exception.ParamName);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void ShouldUseConfiguredClientForMigrationsAndHistory(bool down, bool assemblyName)
        {
            const string collectionName = "InjectedDatabaseTest";
            var client = new Mock<IMongoClient>(MockBehavior.Strict);
            var database = new Mock<IMongoDatabase>(MockBehavior.Strict);
            var history = new Mock<IMongoCollection<MigrationVersion>>();
            var documents = new Mock<IMongoCollection<MongoDB.Bson.BsonDocument>>();
            client.Setup(x => x.GetDatabase("test", null)).Returns(database.Object);
            database.Setup(x => x.GetCollection<MigrationVersion>(nameof(MigrationVersion), null))
                .Returns(history.Object);
            database.Setup(x => x.GetCollection<MongoDB.Bson.BsonDocument>(collectionName, null))
                .Returns(documents.Object);
            var cursor = new Mock<IAsyncCursor<MigrationVersion>>();
            cursor.SetupSequence(x => x.MoveNext(It.IsAny<CancellationToken>())).Returns(true).Returns(false);
            cursor.SetupGet(x => x.Current).Returns(down
                ? new[] { new MigrationVersion(collectionName, 1) }
                : Array.Empty<MigrationVersion>());
            history.Setup(x => x.FindSync(It.IsAny<FilterDefinition<MigrationVersion>>(),
                    It.IsAny<FindOptions<MigrationVersion, MigrationVersion>>(), It.IsAny<CancellationToken>()))
                .Returns(cursor.Object);
            var assembly = typeof(MigrationRunnerTests).Assembly;
            var runner = assemblyName
                ? new MigrationRunner(client.Object, "test", assembly.FullName)
                : new MigrationRunner(client.Object, "test", assembly);

            if (down)
                runner.Down(collectionName, 0);
            else
                runner.Up(collectionName);

            client.Verify(x => x.GetDatabase("test", null), Times.Once);
            documents.Verify(x => x.InsertOne(It.IsAny<MongoDB.Bson.BsonDocument>(),
                It.IsAny<InsertOneOptions>(), It.IsAny<CancellationToken>()), Times.Once);
            if (down)
                history.Verify(x => x.DeleteOne(It.IsAny<FilterDefinition<MigrationVersion>>(),
                    It.IsAny<CancellationToken>()), Times.Once);
            else
                history.Verify(x => x.InsertOne(It.IsAny<MigrationVersion>(),
                    It.IsAny<InsertOneOptions>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Migration("InjectedDatabaseTest", 1)]
        public sealed class InjectedDatabaseMigration : Migration
        {
            public override void Up()
            {
                GetCollection("InjectedDatabaseTest").InsertOne(new MongoDB.Bson.BsonDocument());
            }

            public override void Down()
            {
                GetCollection("InjectedDatabaseTest").InsertOne(new MongoDB.Bson.BsonDocument());
            }
        }

        [Fact]
        public void ShouldNotCreateMigrationRunnerWithNullUrl()
        {
            Assert.Throws<NullReferenceException>(() =>
            {
                var runner = new MigrationRunner((MongoUrl)null, "test", new MigrationFactory());
            });
        }

        [Fact]
        public void ShouldNotCreateMigrationRunnerWithInvalidConnectionString()
        {
            Assert.Throws<MongoConfigurationException>(() =>
            {
                var runner = new MigrationRunner("test", "test", new MigrationFactory());
            });
        }

        [Fact]
        public void ShouldNotCreateMigrationRunnerWithNullFactory()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                var runner = new MigrationRunner("mongodb://valid", "test", factory: null);
            });
        }
    }
}
