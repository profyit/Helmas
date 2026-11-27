using Stateless;
using Stateless.Graph;

namespace FieldEventManagement.Backend.Domain.Events;

public static class EventStateMachine
{
    public static StateMachine<EventStatus, EventTrigger> Create(Func<EventStatus> read, Action<EventStatus> write)
    {
        var machine = new StateMachine<EventStatus, EventTrigger>(read, write);
        Configure(machine);
        return machine;
    }

    public static StateMachine<EventStatus, EventTrigger> Create(EventStatus initial)
    {
        var machine = new StateMachine<EventStatus, EventTrigger>(initial);
        Configure(machine);
        return machine;
    }

    private static void Configure(StateMachine<EventStatus, EventTrigger> machine)
    {
        machine.Configure(EventStatus.New).Permit(EventTrigger.Assign, EventStatus.Assigned).Permit(EventTrigger.Cancel, EventStatus.Cancelled);
        machine.Configure(EventStatus.Assigned).Permit(EventTrigger.Start, EventStatus.InProgress).Permit(EventTrigger.Cancel, EventStatus.Cancelled);
        machine.Configure(EventStatus.InProgress).Permit(EventTrigger.Wait, EventStatus.Waiting).Permit(EventTrigger.Close, EventStatus.Closed).Permit(EventTrigger.Cancel, EventStatus.Cancelled);
        machine.Configure(EventStatus.Waiting).Permit(EventTrigger.Resume, EventStatus.InProgress).Permit(EventTrigger.Cancel, EventStatus.Cancelled);
        machine.Configure(EventStatus.Closed);
        machine.Configure(EventStatus.Cancelled);
    }

    public static string Mermaid() => MermaidGraph.Format(Create(EventStatus.New).GetInfo());
}
