using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Features.Reservations;
using Npgsql;

namespace MyWishes.Api.Tests;

public class ReservationRaceTests
{
    [Fact]
    public void Unique_violation_is_recognised()
    {
        var pg = new PostgresException("duplicate key", "ERROR", "ERROR", "23505");
        var exception = new DbUpdateException("Save failed", pg);

        Assert.True(ReservationEndpoints.IsDuplicateReservationViolation(exception));
    }

    [Fact]
    public void Foreign_key_violation_is_not_duplicate()
    {
        var pg = new PostgresException("fk", "ERROR", "ERROR", "23503");
        var exception = new DbUpdateException("Save failed", pg);

        Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(exception));
    }

    [Fact]
    public void Non_postgres_failure_is_not_duplicate()
    {
        var exception = new DbUpdateException("Save failed", new InvalidOperationException());

        Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(exception));
    }
}
