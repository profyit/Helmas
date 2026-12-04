using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Persistence.Entities;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class CommandIdentifierTests
{
    [Fact]
    public void RecipientIdentitiesAreAllocatedOnDemandAndRemainStableAcrossRetries()
    {
        var ids = new CommandIdentifiers(TimeProvider.System);
        var first = ids.Notification("recipient", NotificationKind.CommentAdded);
        Assert.Equal(first, ids.Notification("recipient", NotificationKind.CommentAdded));
        Assert.NotEqual(first, ids.Notification("recipient", NotificationKind.StatusChanged));
        Assert.NotEqual(first, ids.Notification("another-recipient", NotificationKind.CommentAdded));
        var invalidation = ids.Invalidation("recipient");
        Assert.Equal(invalidation, ids.Invalidation("recipient"));
        Assert.NotEqual(invalidation, ids.Invalidation("another-recipient"));
        Assert.NotEqual(Guid.Empty, first.Notification);
        Assert.NotEqual(first.Notification, first.Outbox);
    }
}
