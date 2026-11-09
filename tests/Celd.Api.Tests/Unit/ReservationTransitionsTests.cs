using Celd.Api.Domain;
using Xunit;

namespace Celd.Api.Tests.Unit;

/// <summary>UT-LIFE-01 (BR-RES-003): solo 3 combinaciones (estado, acción, rol) son legales; todas las demás se rechazan.</summary>
public class ReservationTransitionsTests
{
    public static IEnumerable<object[]> AllCombinations()
    {
        foreach (var status in Enum.GetValues<ReservationStatus>())
        foreach (var action in Enum.GetValues<ReservationAction>())
        foreach (var role in new[] { Roles.Student, Roles.Staff, "Visitor", "" })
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
            _ => (false, from, ""),
        };

        var allowed = ReservationTransitions.TryTransition(from, action, role, out var to, out var eventType);

        Assert.Equal(expected.Item1, allowed);
        Assert.Equal(expected.Item2, to);
        Assert.Equal(expected.Item3, eventType);
    }

    [Fact(DisplayName = "UT-LIFE-01 exactamente 3 transiciones legales en toda la matriz")]
    public void Exactly_three_legal_combinations()
    {
        var legal = AllCombinations()
            .Count(c => ReservationTransitions.TryTransition((ReservationStatus)c[0], (ReservationAction)c[1], (string)c[2], out _, out _));
        Assert.Equal(3, legal);
    }

    [Theory(DisplayName = "UT-LIFE-01 estados activos")]
    [InlineData(ReservationStatus.Reserved, true)]
    [InlineData(ReservationStatus.CheckedOut, true)]
    [InlineData(ReservationStatus.Cancelled, false)]
    [InlineData(ReservationStatus.Returned, false)]
    public void Active_states(ReservationStatus status, bool active) =>
        Assert.Equal(active, ReservationTransitions.IsActive(status));
}
