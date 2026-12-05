using System.Text.Json;
using FieldEventManagement.Contracts;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class ReceiptContractTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void UndefinedDispositionCannotCreateASuccessReceipt(int disposition)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => BackendReceipt.Create(
            Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, (IngestionReceiptDisposition)disposition));
        Assert.Equal("disposition", error.ParamName);
    }

    [Theory]
    [InlineData(IngestionReceiptDisposition.Created, "created", 1)]
    [InlineData(IngestionReceiptDisposition.AlreadyAccepted, "alreadyAccepted", 2)]
    public void TypedReceiptsPreservePublishedRestTokensAndExplicitGrpcMapping(IngestionReceiptDisposition disposition, string wireValue, int grpcValue)
    {
        var receipt = BackendReceipt.Create(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, disposition);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var json = JsonSerializer.Serialize(receipt, options);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(wireValue, document.RootElement.GetProperty("disposition").GetString());
        Assert.Equal(4, document.RootElement.EnumerateObject().Count());
        var restored = JsonSerializer.Deserialize<BackendReceipt>(json, options);
        Assert.NotNull(restored);
        Assert.Equal(disposition, restored.GetDisposition());
        var protobuf = ProtobufEventMapping.ToProtobufReceipt(restored);
        Assert.Equal(grpcValue, (int)protobuf.Disposition);
        Assert.True(ProtobufEventMapping.IsValidReceipt(protobuf, receipt.AcceptedMessageId));
    }

    [Theory]
    [InlineData("Created")]
    [InlineData("unknown")]
    public void UnknownRestDispositionCannotBecomeAValidGrpcReceipt(string wireValue)
    {
        var receipt = new BackendReceipt(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, wireValue);
        Assert.Null(receipt.GetDisposition());
        Assert.Throws<ArgumentException>(() => ProtobufEventMapping.ToProtobufReceipt(receipt));
    }
}
