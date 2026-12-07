using Celd.Api.Data;
using Celd.Api.Domain;
using Xunit;

namespace Celd.Api.Tests.Unit;

/// <summary>
/// UT-LIFE-01 (BR-RES-003): solo 4 combinaciones (estado, acción, rol) son legales: las 3 del SRS y el vencimiento
/// de CR-02, que solo puede aplicar el sistema. Todas las demás se rechazan.
/// </summary>
public class ReservationTransitionsTests
{
    public static IEnumerable<object[]> AllCombinations()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        foreach (var action in Enum.GetValues<ReservationAction>())
        foreach (var role in new[] { Roles.Student, Roles.Staff, Roles.System, "Visitor", "" })
        {
            yield return new object[] { status, action, role };
        }
    }

    [Theory(DisplayName = "UT-LIFE-01 matriz completa de transiciones")]
    [MemberData(nameof(AllCombinations))]
    public void Only_the_three_legal_transitions_are_allowed(ReservationStatus from, ReservationAction action, string role)
    {
        var expected = (from, action, role) switch
        {
            (ReservationStatus.Reserved, ReservationAction.Pickup, Roles.Staff) => (true, ReservationStatus.CheckedOut, "PickedUp"),
            (ReservationStatus.Reserved, ReservationAction.Cancel, Roles.Student) => (true, ReservationStatus.Cancelled, "Cancelled"),
            (ReservationStatus.CheckedOut, ReservationAction.Return, Roles.Staff) => (true, ReservationStatus.Returned, "Returned"),
            (ReservationStatus.Reserved, ReservationAction.Expire, Roles.System) => (true, ReservationStatus.Cancelled, "Expired"),
            _ => (false, from, ""),
        };

        var allowed = ReservationTransitions.TryTransition(from, action, role, out var to, out var eventType);

        Assert.Equal(expected.Item1, allowed);
        Assert.Equal(expected.Item2, to);
        Assert.Equal(expected.Item3, eventType);
    }

    [Fact(DisplayName = "UT-LIFE-01 exactamente 4 transiciones legales en toda la matriz (3 del SRS + vencimiento de CR-02)")]
    public void Exactly_three_legal_combinations()
    {
        var legal = AllCombinations()
            .Count(c => ReservationTransitions.TryTransition((ReservationStatus)c[0], (ReservationAction)c[1], (string)c[2], out _, out _));
        Assert.Equal(4, legal);
    }

    [Theory(DisplayName = "UT-LIFE-01 estados activos")]
    [InlineData(ReservationStatus.Reserved, true)]
    [InlineData(ReservationStatus.CheckedOut, true)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Returned, false)]
    public void Active_states(ReservationStatus status, bool active) =>
        Assert.Equal(active, ReservationTransitions.IsActive(status));

    [Theory(DisplayName = "UT-LIFE-02 Apply: transición legal cambia el estado y crea su History Event")]
    [InlineData(ReservationStatus.Reserved, ReservationAction.Pickup, Roles.Staff, ReservationStatus.CheckedOut, "PickedUp")]
    [InlineData(ReservationStatus.Reserved, ReservationAction.Cancel, Roles.Student, ReservationStatus.Cancelled, "Cancelled")]
    [InlineData(ReservationStatus.CheckedOut, ReservationAction.Return, Roles.Staff, ReservationStatus.Returned, "Returned")]
    [InlineData(ReservationStatus.Reserved, ReservationAction.Expire, Roles.System, ReservationStatus.Cancelled, "Expired")]
    public void Apply_legal_changes_status_and_builds_event(
        ReservationStatus from, ReservationAction action, string role, ReservationStatus to, string eventType)
    {
        var reservation = new Reservation { Id = Guid.NewGuid(), Status = from };
        var actor = Guid.NewGuid();
        var at = new DateTime(2026, 11, 30, 15, 0, 0, DateTimeKind.Utc);

        var e = ReservationTransitions.Apply(reservation, action, role, actor, at);

        Assert.NotNull(e);
        Assert.Equal(to, reservation.Status);
        Assert.Equal(reservation.Id, e!.ReservationId);
        Assert.Equal(eventType, e.EventType);
        Assert.Equal(to, e.ResultingStatus);
        Assert.Equal(actor, e.ActorUserId);
        Assert.Equal(at, e.OccurredAtUtc);
        Assert.NotEqual(Guid.Empty, e.Id);
    }

    [Theory(DisplayName = "UT-LIFE-02 Apply: transición ilegal no crea evento ni toca la reserva")]
    [MemberData(nameof(AllCombinations))]
    public void Apply_illegal_leaves_reservation_untouched(ReservationStatus from, ReservationAction action, string role)
    {
        if (ReservationTransitions.TryTransition(from, action, role, out _, out _))
        {
            return; // las legales se cubren arriba
        }

        var reservation = new Reservation { Id = Guid.NewGuid(), Status = from };
        var e = ReservationTransitions.Apply(reservation, action, role, Guid.NewGuid(), DateTime.UtcNow);

        Assert.Null(e);
        Assert.Equal(from, reservation.Status);
    }

    [Fact(DisplayName = "UT-LIFE-02 CreatedEvent: evento Created → Reserved con actor y hora")]
    public void Created_event()
    {
        var reservation = new Reservation { Id = Guid.NewGuid(), Status = ReservationStatus.Reserved };
        var actor = Guid.NewGuid();
        var at = DateTime.UtcNow;

        var e = ReservationTransitions.CreatedEvent(reservation, actor, at);

        Assert.Equal(("Created", ReservationStatus.Reserved, actor, at, reservation.Id), (e.EventType, e.ResultingStatus, e.ActorUserId, e.OccurredAtUtc, e.ReservationId));
    }
}
