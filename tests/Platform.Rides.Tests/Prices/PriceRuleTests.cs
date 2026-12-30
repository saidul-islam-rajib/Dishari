using Platform.Dangers;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Tests.Prices;

public sealed class PriceRuleTests
{
    private static readonly DateTime _sunday = new(2027, 1, 10, 12, 0, 0);
    private static readonly DateTimeOffset _now = new(_sunday, TimeSpan.Zero);
    private static readonly Route _route = new(5_300, 900, [new Place(0, 0), new Place(0, 0.05)]);

    private static readonly PriceDetails _details = new()
    {
        StartPaisa = 3_000,
        KilometrePaisa = 1_250,
        MinutePaisa = 75,
        LeastPaisa = 5_000,
        QuickPercent = 20,
        SaverPercent = 10,
        SaverWaitMinutes = 8,
    };

    [Fact]
    public void Every_part_is_whole_taka_and_the_parts_make_the_total()
    {
        var price = Count(_details);
        price.Parts.ShouldBe(
        [
            new PricePart(PricePartKind.Start, 3_000),
            new PricePart(PricePartKind.Distance, 6_600),
            new PricePart(PricePartKind.Time, 1_100),
        ]);
        (price.Total(), price.BusyReason).ShouldBe((10_700, null));
    }

    [Fact]
    public void Half_a_taka_is_rounded_up() =>
        Count(_details with { StartPaisa = 2_950 }).Parts[0].Paisa.ShouldBe(3_000);

    [Fact]
    public void A_short_ride_costs_the_least_price()
    {
        var price = Count(_details, route: new Route(100, 20, _route.Line));
        price.Total().ShouldBe(5_000);
        price.Parts.ShouldContain(part => part.Kind == PricePartKind.Least);
        Count(_details with { LeastPaisa = 10_700 }).Parts.ShouldNotContain(part => part.Kind == PricePartKind.Least);
    }

    [Fact]
    public void Quick_costs_more_and_saver_costs_less()
    {
        Count(_details, PriceLevel.Quick).Parts[^1].ShouldBe(new PricePart(PricePartKind.Quick, 2_100));
        Count(_details, PriceLevel.Saver).Parts[^1].ShouldBe(new PricePart(PricePartKind.Saver, -1_100));
        Create(_details with { QuickPercent = 0, SaverPercent = 0 }).Offers(PriceLevel.Quick).ShouldBeFalse();
        Create(_details with { QuickPercent = 0, SaverPercent = 0 }).Offers(PriceLevel.Saver).ShouldBeFalse();
        Create(_details with { QuickPercent = 0, SaverPercent = 0 }).Offers(PriceLevel.Normal).ShouldBeTrue();
    }

    [Theory]
    [InlineData(11, 59, 0)]
    [InlineData(12, 0, 2_100)]
    [InlineData(12, 59, 2_100)]
    [InlineData(13, 0, 0)]
    public void Busy_hours_begin_and_end_on_the_minute(int hour, int minute, long extra)
    {
        var details = _details with { BusyHours = [Busy(12, 13, 20)] };
        var price = Count(details, local: _sunday.Date.AddHours(hour).AddMinutes(minute));
        price.Total().ShouldBe(10_700 + extra);
        price.BusyReason.ShouldBe(extra > 0 ? BusyReason.Hours : null);
    }

    [Fact]
    public void Two_busy_reasons_never_add_up_and_never_pass_the_limit()
    {
        var rule = Create(_details with { BusyHours = [Busy(12, 13, 20), Busy(11, 14, 30)] });
        rule.Count(_route, PriceLevel.Normal, Moment()).BusyPercent.ShouldBe(30);

        rule.SetBusy(new BusyNow(100, BusyReason.Rain, _now.AddMinutes(1)));
        var rush = rule.Count(_route, PriceLevel.Normal, Moment());
        (rush.BusyPercent, rush.BusyReason).ShouldBe((50, BusyReason.Rain));

        rule.SetBusy(new BusyNow(25, BusyReason.Rain, _now.AddMinutes(1)));
        rule.Count(_route, PriceLevel.Normal, Moment()).BusyReason.ShouldBe(BusyReason.Hours);

        rule.SetBusy(new BusyNow(40, BusyReason.Rain, _now));
        var over = rule.Count(_route, PriceLevel.Normal, Moment());
        (over.BusyPercent, over.BusyReason).ShouldBe((30, BusyReason.Hours));
    }

    [Fact]
    public void A_toll_is_its_own_line_only_when_the_way_passes_it()
    {
        var details = _details with
        {
            Extras = [new KnownExtra("Invented bridge", new Place(0.0001, 0.02), 1_000), new KnownExtra("Far bridge", new Place(0.01, 0.02), 9_000)],
        };
        var price = Count(details);
        price.Parts[^1].ShouldBe(new PricePart(PricePartKind.Extra, 1_000, "Invented bridge"));
        price.Total().ShouldBe(11_700);
    }

    [Fact]
    public void Our_fee_leaves_out_the_tolls()
    {
        var price = new Price([new PricePart(PricePartKind.Start, 10_700), new PricePart(PricePartKind.Extra, 1_000, "Bridge")]);
        price.Fee(10).ShouldBe(1_100);
        price.Fee(0).ShouldBe(0);
    }

    [Theory]
    [InlineData(1, 1, 5, 5, true)]
    [InlineData(5, 5, 1, 1, true)]
    [InlineData(1, 1, 1, 1, false)]
    [InlineData(1, 1, 9, 9, false)]
    public void A_fixed_price_counts_in_both_directions(double fromSide, double fromUp, double toSide, double toUp, bool fits)
    {
        var price = new FixedPrice(
            new FixedPriceId(Guid.CreateVersion7()), new FixedPriceDetails("Airport", "Car", Square(0), Square(4), 50_000));
        price.Fits("Car", new Place(fromSide, fromUp), new Place(toSide, toUp)).ShouldBe(fits);
        price.Fits("Bike", new Place(fromSide, fromUp), new Place(toSide, toUp)).ShouldBeFalse();
        price.ToPrice().Total().ShouldBe(50_000);
    }

    private static Place[] Square(double from) => [new(from, from), new(from, from + 2), new(from + 2, from + 2), new(from + 2, from)];

    private static BusyHours Busy(int from, int to, int percent) =>
        new(new OpeningHours(DayOfWeek.Sunday, new TimeOnly(from, 0), new TimeOnly(to, 0)), percent);

    private static Price Count(PriceDetails details, PriceLevel level = PriceLevel.Normal, Route? route = null, DateTime? local = null) =>
        Create(details).Count(route ?? _route, level, Moment(local));

    private static PriceMoment Moment(DateTime? local = null) => new(local ?? _sunday, _now, 50, 60);

    private static PriceRule Create(PriceDetails details) =>
        new(new PriceRuleId(Guid.CreateVersion7()), new RideAreaId(Guid.CreateVersion7()), "Bike", details);
}
