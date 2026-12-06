using Microsoft.EntityFrameworkCore;
using MyWishes.Api.Features.Reservations;
using Npgsql;

namespace MyWishes.Api.Tests;

public class ReservationRaceTests
{
    [Fact]
    public void WishItemId_constraint_is_the_duplicate_marker()
    {
        Assert.True(ReservationEndpoints.IsWishItemIdUniqueViolation("IX_Reservations_WishItemId"));
    }

    [Theory]
    [InlineData("IX_Reservations_ManageToken")]
    [InlineData(null)]
    [InlineData("")]
    public void Other_constraints_are_not_the_duplicate_marker(string? constraintName)
    {
        Assert.False(ReservationEndpoints.IsWishItemIdUniqueViolation(constraintName));
    }

    [Fact]
    public void Foreign_key_violation_is_not_duplicate()
    {
        var pg = new PostgresException("fk", "ERROR", "ERROR", "23503");
        Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(new DbUpdateException("Save failed", pg)));
    }

    [Fact]
    public void Unique_violation_without_wishitem_constraint_is_not_duplicate()
    {
        // SqlState 23505, но ConstraintName недоступен (null) — считаем не гонкой на WishItemId.
        var pg = new PostgresException("duplicate key", "ERROR", "ERROR", "23505");
        Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(new DbUpdateException("Save failed", pg)));
    }

    [Fact]
    public void Non_postgres_failure_is_not_duplicate()
    {
        var exception = new DbUpdateException("Save failed", new InvalidOperationException());
        Assert.False(ReservationEndpoints.IsDuplicateReservationViolation(exception));
    }
}
