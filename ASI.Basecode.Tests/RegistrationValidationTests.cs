using System;
using ASI.Basecode.Services.Services;
using Xunit;

namespace ASI.Basecode.Tests
{
    /// <summary>Pure rules behind the Registration Validation requirement.</summary>
    public class RegistrationValidationTests
    {
        private static readonly DateTime Start = new DateTime(2026, 11, 6, 9, 0, 0);
        private static readonly DateTime End = new DateTime(2026, 11, 6, 17, 0, 0);
        private static readonly DateTime Deadline = new DateTime(2026, 11, 5, 18, 0, 0);

        [Theory]
        [InlineData(EventStatuses.Draft)]
        [InlineData(EventStatuses.Cancelled)]
        [InlineData(EventStatuses.Completed)]
        [InlineData(EventStatuses.RegistrationClosed)]
        [InlineData(EventStatuses.Ongoing)]
        public void GetAvailability_ClosedEventStates_RejectRegistration(string status)
        {
            var availability = EventRules.GetAvailability(
                status, Start, End, Deadline, new DateTime(2026, 11, 5, 12, 0, 0));

            Assert.False(availability.CanRegister);
            Assert.False(string.IsNullOrWhiteSpace(availability.Reason));
        }

        [Theory]
        [InlineData(EventStatuses.Published)]
        [InlineData(EventStatuses.RegistrationOpen)]
        public void GetAvailability_OpenEventStates_AcceptRegistrationBeforeDeadline(string status)
        {
            var availability = EventRules.GetAvailability(
                status, Start, End, Deadline, new DateTime(2026, 11, 5, 12, 0, 0));

            Assert.True(availability.CanRegister);
            Assert.True(string.IsNullOrWhiteSpace(availability.Reason));
        }

        [Fact]
        public void GetAvailability_AfterDeadline_IsRejected()
        {
            var availability = EventRules.GetAvailability(
                EventStatuses.RegistrationOpen, Start, End, Deadline, Deadline.AddSeconds(1));

            Assert.False(availability.CanRegister);
            Assert.Contains("deadline", availability.Reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void GetAvailability_AfterEventEnded_IsRejectedEvenWhenStoredAsOpen()
        {
            var availability = EventRules.GetAvailability(
                EventStatuses.RegistrationOpen, Start, End, Deadline, End.AddSeconds(1));

            Assert.False(availability.CanRegister);
            Assert.Contains("ended", availability.Reason, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void GetAvailability_AtTheDeadline_IsStillOpen()
        {
            var availability = EventRules.GetAvailability(
                EventStatuses.RegistrationOpen, Start, End, Deadline, Deadline);

            Assert.True(availability.CanRegister);
        }

        [Theory]
        [InlineData(RegistrationStatuses.Registered, true)]
        [InlineData(RegistrationStatuses.Confirmed, true)]
        [InlineData(RegistrationStatuses.Waitlisted, false)]
        [InlineData(RegistrationStatuses.Cancelled, false)]
        [InlineData(null, false)]
        [InlineData("", false)]
        public void IsConfirmed_OnlyAcceptsRegisteredAndConfirmed(string status, bool expected)
        {
            Assert.Equal(expected, RegistrationStatuses.IsConfirmed(status));
        }
    }
}
