using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Enums;
using FluentAssertions;

namespace FuelService.UnitTests;

public class AlertLifecycleDomainTests
{
    private static FuelAlert CreateNewAlert()
        => FuelAlert.Create(
            Guid.NewGuid(), 1, Guid.NewGuid(), 100,
            AlertType.PossibleFuelLoss, AlertSeverity.High,
            0.75, 15.0, 11.0, 20.0, "rule-v1", "Inspect vehicle");

    [Fact]
    public void NewAlert_HasStatusNew()
    {
        var alert = CreateNewAlert();
        alert.Status.Should().Be(AlertStatus.New);
    }

    [Fact]
    public void StartReview_FromNew_TransitionsToUnderReview()
    {
        var alert = CreateNewAlert();
        alert.StartReview("reviewer1");
        alert.Status.Should().Be(AlertStatus.UnderReview);
        alert.ReviewedBy.Should().Be("reviewer1");
    }

    [Fact]
    public void Confirm_FromUnderReview_TransitionsToConfirmed()
    {
        var alert = CreateNewAlert();
        alert.StartReview("reviewer1");
        alert.Confirm("Confirmed after field check", "reviewer1");
        alert.Status.Should().Be(AlertStatus.Confirmed);
    }

    [Fact]
    public void Dismiss_FromUnderReview_TransitionsToDismissed()
    {
        var alert = CreateNewAlert();
        alert.StartReview("reviewer1");
        alert.Dismiss("False positive", "reviewer1");
        alert.Status.Should().Be(AlertStatus.Dismissed);
    }

    [Fact]
    public void StartReview_FromUnderReview_ThrowsInvalidOperation()
    {
        var alert = CreateNewAlert();
        alert.StartReview("reviewer1");
        Action act = () => alert.StartReview("reviewer2");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Confirm_FromNew_ThrowsInvalidOperation()
    {
        var alert = CreateNewAlert();
        Action act = () => alert.Confirm("note", "reviewer1");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void NewAlert_RaisesFuelAlertCreatedDomainEvent()
    {
        var alert = CreateNewAlert();
        alert.DomainEvents.Should().ContainSingle(e => e is Fleet.FuelService.Domain.Events.FuelAlertCreatedDomainEvent);
    }
}
