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
}
