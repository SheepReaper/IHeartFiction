using System.Security.Claims;

using IHFiction.FictionApi.Features.Reading;
using IHFiction.SharedKernel.Infrastructure;

using NSubstitute;

using Wolverine;

namespace IHFiction.UnitTests.Features.Reading;

public sealed class RecordWorkReadDispatchTests
{
    [Fact]
    public async Task QualifiedAnonymousRead_PublishesDurableWorkReadRequest()
    {
        IMessageBus bus = Substitute.For<IMessageBus>();
        RecordWorkRead useCase = new(bus, TimeProvider.System);
        Ulid workId = Ulid.NewUlid();

        Result<RecordWorkRead.RecordWorkReadResponse> result = await useCase.HandleAsync(
            workId,
            new RecordWorkRead.RecordWorkReadBody(10, true),
            new ClaimsPrincipal(new ClaimsIdentity()),
            "valid-device-id",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        await bus.Received(1).PublishAsync(Arg.Is<RecordWorkReadRequested>(request =>
            request != null &&
            request.WorkId == workId
            && request.AuthenticatedUserId == null
            && request.DeviceId == "valid-device-id"
            && request.QualifiedAt != default));
    }

    [Fact]
    public async Task UnqualifiedRead_DoesNotPublishWorkReadRequest()
    {
        IMessageBus bus = Substitute.For<IMessageBus>();
        RecordWorkRead useCase = new(bus, TimeProvider.System);

        Result<RecordWorkRead.RecordWorkReadResponse> result = await useCase.HandleAsync(
            Ulid.NewUlid(),
            new RecordWorkRead.RecordWorkReadBody(9, true),
            new ClaimsPrincipal(new ClaimsIdentity()),
            "valid-device-id",
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        await bus.DidNotReceive().PublishAsync(Arg.Any<RecordWorkReadRequested>());
    }
}
