namespace Api.IntegrationTests.Tests;

using Shared.Formatting;
using Shouldly;
using Xunit;

/// <summary>
/// Every stored timestamp is UTC. Formatting it as-is under "en-GB" produces the right digits
/// but the wrong clock hour (and, right after midnight, sometimes the wrong calendar day)
/// whenever the UK is on British Summer Time (late March to late October).
/// </summary>
public sealed class BritishCultureTests
{
    [Fact]
    public void A_july_utc_instant_displays_as_one_hour_ahead_under_bst()
    {
        // 2026-07-01 23:30 UTC is 2026-07-02 00:30 in the UK (BST, UTC+1) — both the hour and
        // the calendar day change.
        var utc = new DateTime(2026, 7, 1, 23, 30, 0, DateTimeKind.Utc);

        utc.ToBritishDateTime().ShouldBe("02/07/2026 00:30");
        utc.ToBritishDate().ShouldBe("02/07/2026");
    }

    [Fact]
    public void A_january_utc_instant_is_unchanged_outside_bst()
    {
        var utc = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

        utc.ToBritishDateTime().ShouldBe("15/01/2026 10:00");
    }

    [Fact]
    public void The_zero_date_sentinel_displays_as_unknown_instead_of_year_one()
    {
        // What MySqlConnector's ConvertZeroDateTime=true produces for a legacy "0000-00-00".
        var sentinel = DateTime.MinValue;

        sentinel.ToBritishDate().ShouldBe("—");
        sentinel.ToBritishDateTime().ShouldBe("—");
    }

    [Fact]
    public void UkMidnightToUtc_during_bst_is_one_hour_before_utc_midnight()
    {
        // UK midnight on 1 July (BST, UTC+1) is 23:00 UTC on 30 June — an export filter using
        // this must include that hour, not just >= UTC midnight of the requested date.
        BritishCulture.UkMidnightToUtc(new DateOnly(2026, 7, 1))
            .ShouldBe(new DateTime(2026, 6, 30, 23, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void UkMidnightToUtc_outside_bst_matches_utc_midnight()
    {
        BritishCulture.UkMidnightToUtc(new DateOnly(2026, 1, 15))
            .ShouldBe(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void UkMidnightToUtc_on_the_spring_forward_date_does_not_throw()
    {
        // UK clocks skip 01:00-01:59 on this date, but the transition itself happens at 01:00 —
        // midnight is never inside the skipped hour, so this must resolve cleanly to UTC midnight
        // (still GMT until the 1am transition).
        BritishCulture.UkMidnightToUtc(new DateOnly(2026, 3, 29))
            .ShouldBe(new DateTime(2026, 3, 29, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void UkMidnightToUtc_on_the_fall_back_date_does_not_throw()
    {
        // UK clocks go back from 02:00 BST to 01:00 GMT on this date, repeating the 01:00-01:59
        // hour — but that's well after midnight, which is still unambiguously BST (the previous
        // day's clocks haven't gone back yet).
        BritishCulture.UkMidnightToUtc(new DateOnly(2026, 10, 25))
            .ShouldBe(new DateTime(2026, 10, 24, 23, 0, 0, DateTimeKind.Utc));
    }
}
