using System.Reflection;

using FluentAssertions;

using IHFiction.Data.Authors.Domain;
using IHFiction.Data.Contexts;
using IHFiction.Data.Stories.Domain;
using IHFiction.FictionApi.Common;
using IHFiction.FictionApi.Features.Authoring;
using IHFiction.SharedKernel.Infrastructure;

using Microsoft.EntityFrameworkCore;

using MongoDB.Bson;
using MongoDB.Driver;

using NSubstitute;

namespace IHFiction.UnitTests.Features.Authoring;

public class ConvertStoryTypeTests
{
    [Fact]
    public void UpgradeOneShotToChaptered_MovesWorkBodyIdToNewChapter()
    {
        // Arrange - create in-memory db contexts
        DbContextOptions<FictionDbContext> fictionOptions = new DbContextOptionsBuilder<FictionDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        using FictionDbContext fictionContext = new(fictionOptions);

        IMongoCollection<WorkBody> workBodies = Substitute.For<IMongoCollection<WorkBody>>();

        // create author and story with an existing WorkBodyId
        Author author = new() { Id = Ulid.NewUlid(), Name = "Author" };
        fictionContext.Authors.Add(author);

        ObjectId originalWorkBodyId = ObjectId.GenerateNewId();

        Story story = new()

        {
            Id = Ulid.NewUlid(),
            Title = "One-shot",
            Description = "One-shot description",
            Owner = author,
            OwnerId = author.Id,
            WorkBodyId = originalWorkBodyId
        };

        fictionContext.Stories.Add(story);
        fictionContext.SaveChanges();

        // create the use-case instance - services are simple concrete instances wired to the in-memory FictionDbContext
        EntityLoaderService entityLoader = new(fictionContext);
        UserService userService = new(fictionContext);
        AuthorizationService authorization = new(fictionContext, userService);

        ConvertStoryType useCase = new(fictionContext, workBodies, entityLoader, authorization);

        // Use reflection to call the private UpgradeOneShotToChaptered method
        MethodInfo? method = typeof(ConvertStoryType).GetMethod("UpgradeOneShotToChaptered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        method.Should().NotBeNull();

        object?[] parameters = [story, null];

        // Act
        Result result = (Result)method!.Invoke(useCase, parameters)!;
        Work? modifiedWork = parameters[1] as Work;

        // Assert - conversion succeeded
        result.IsSuccess.Should().BeTrue();
        modifiedWork.Should().NotBeNull();
        modifiedWork.Should().BeOfType<Chapter>();

        Chapter chapter = (Chapter)modifiedWork!;
        chapter.WorkBodyId.Should().Be(originalWorkBodyId);

        // Story should no longer have the WorkBodyId
        story.WorkBodyId.Should().BeNull();

        // The chapter should have been added to the Fiction context Chapters set
        fictionContext.Chapters.Local.Should().ContainSingle(c => c.WorkBodyId == originalWorkBodyId);
    }
}
