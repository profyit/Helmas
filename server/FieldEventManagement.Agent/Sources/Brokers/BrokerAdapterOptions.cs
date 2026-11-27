namespace FieldEventManagement.Agent.Sources.Brokers;

public sealed class BrokerAdapterOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string Address { get; set; } = "";
}
