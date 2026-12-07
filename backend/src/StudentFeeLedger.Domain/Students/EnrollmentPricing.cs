namespace StudentFeeLedger.Domain.Students;

/// <summary>
/// Pure pricing rules for enrolment. All money is whole taka
/// (<c>int</c>); only the discount percentage is decimal (0–100, max
/// 2 decimals). Every method is deterministic and side-effect free, so
/// it is unit-testable without a database.
///
/// The brief defines the total discount as
/// <c>totalFee × discountPercent ÷ 100</c>, rounded to whole taka with
/// .5 rounding up (87.5 → 88). The enrolment screen must also show a
/// discount per course, so the total discount is split across the
/// courses by the largest-remainder method: each course's exact share
/// (<c>fee × percent ÷ 100</c>) is floored, and the remaining whole
/// taka (always between 0 and the course count) go one at a time to
/// the courses with the largest fractional remainders, ties broken by
/// course order. That guarantees the per-course discounts always add
/// up to exactly the defined total discount, and every per-course
/// payable is its fee minus its discount.
/// </summary>
public static class EnrollmentPricing
{
    /// <summary>
    /// Rounds a non-negative decimal to whole taka, .5 rounding up.
    /// (For non-negative values <see
    /// cref="MidpointRounding.AwayFromZero"/> is exactly round-half-up.)
    /// </summary>
    public static int RoundHalfUpToWholeTaka(decimal value)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Value must not be negative.");
        }

        return (int)Math.Round(value, 0, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// The total discount for a total fee at a given percentage, per
    /// the brief's formula. The percentage must already be validated
    /// (0–100, max 2 decimals).
    /// </summary>
    public static int TotalDiscount(long totalFee, decimal discountPercent)
    {
        if (totalFee < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalFee), totalFee, "Total fee must not be negative.");
        }

        return RoundHalfUpToWholeTaka(totalFee * discountPercent / 100m);
    }

    /// <summary>
    /// Splits a total discount across the given course fees by the
    /// largest-remainder method. Returns one discount per fee, in the
    /// same order as the input, summing to exactly
    /// <c>TotalDiscount(sum(fees), discountPercent)</c>. Each discount
    /// is between 0 and its course's fee, so no per-course payable
    /// ever goes negative.
    /// </summary>
    public static IReadOnlyList<int> SplitDiscount(IReadOnlyList<int> fees, decimal discountPercent)
    {
        if (fees is null)
        {
            throw new ArgumentNullException(nameof(fees));
        }

        if (fees.Count == 0)
        {
            throw new ArgumentException("At least one fee is required.", nameof(fees));
        }

        foreach (var fee in fees)
        {
            if (fee < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fees), fee, "Course fees must not be negative.");
            }
        }

        var totalFee = fees.Sum(f => (long)f);
        var totalDiscount = TotalDiscount(totalFee, discountPercent);

        if (totalDiscount == 0)
        {
            return fees.Select(_ => 0).ToList();
        }

        // Exact share per course, floored; the leftover whole taka go
        // to the largest fractional remainders (ties: course order).
        var exact = fees.Select(f => f * discountPercent / 100m).ToList();
        var discounts = exact.Select(e => (int)Math.Floor(e)).ToList();
        var leftover = totalDiscount - discounts.Sum();

        // Leftover is always 0..count: it equals
        // round(sum of fractional parts), and each fractional part
        // is below 1, so it never exceeds the number of courses with
        // a non-zero fractional part — and those courses sort first,
        // so a zero-fee course (fractional part 0) never receives a
        // taka it cannot hold.
        var order = Enumerable.Range(0, fees.Count)
            .OrderByDescending(i => exact[i] - Math.Floor(exact[i]))
            .ThenBy(i => i)
            .ToList();

        for (var k = 0; k < leftover; k++)
        {
            discounts[order[k]]++;
        }

        return discounts;
    }
}
