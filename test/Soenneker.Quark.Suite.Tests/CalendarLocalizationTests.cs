using System;
using System.Globalization;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;
using AwesomeAssertions;
using Bunit;
using System.Threading;

namespace Soenneker.Quark.Suite.Tests;

public sealed partial class RenderedShadcnParityTests
{
    [Test]
    public async ValueTask Calendar_invariant_globalization_renders_and_selects_a_date(CancellationToken cancellationToken)
    {
        DateOnly? selected = null;
        var cut = Render<Calendar>(parameters => parameters
            .Add(component => component.DisplayMonth, new DateOnly(2026, 9, 1))
            .Add(component => component.CultureName, "en-US")
            .Add(component => component.SelectedDateChanged, value => selected = value));

        cut.Find("table.rdp-month_grid").GetAttribute("aria-label").Should().Be("September 2026");
        await cut.Find("td[data-day='2026-09-15'] button").ClickAsync();
        selected.Should().Be(new DateOnly(2026, 9, 15));
    }

    [Test]
    public void Calendar_dropdown_month_uses_destination_culture_name()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(component => component.CaptionLayout, "dropdown")
            .Add(component => component.DisplayMonth, new DateOnly(2026, 4, 1))
            .Add(component => component.CultureName, "es-ES"));

        cut.Find("select.rdp-months_dropdown option[value='3']").TextContent.Should().Be("abr");
        cut.Find(".rdp-caption_label span").TextContent.Should().Be("abr");
    }

    [Test]
    public void Calendar_label_caption_month_uses_destination_culture_name()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(component => component.DisplayMonth, new DateOnly(2026, 4, 1))
            .Add(component => component.CultureName, "es-ES"));

        cut.Find("table.rdp-month_grid").GetAttribute("aria-label").Should().Be("abril 2026");
        cut.Find(".rdp-caption_label").TextContent.Should().Be("abril 2026");
    }

    [Test]
    public void Calendar_month_navigation_is_positioned_in_caption_row()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(component => component.DisplayMonth, new DateOnly(2026, 5, 1)));

        var navClass = cut.Find("[role=group].rdp-nav").GetAttribute("class")!;

        navClass.Should().Contain("absolute");
        navClass.Should().Contain("top-0");
        navClass.Should().Contain("inset-x-0");
        navClass.Should().NotContain("inset-0");
    }

    [Test]
    public void Calendar_rtl_navigation_chevrons_keep_physical_direction()
    {
        var cut = Render<Calendar>(parameters => parameters
            .Add(component => component.DisplayMonth, new DateOnly(2026, 5, 1))
            .Add(component => component.Dir, "rtl"));

        var calendarClass = cut.Find("[data-slot='calendar']").GetAttribute("class")!;

        calendarClass.Should().NotContain("rdp-button_next>svg");
        calendarClass.Should().NotContain("rdp-button_previous>svg");
        cut.Find(".rdp-button_previous svg").GetAttribute("class").Should().NotContain("cn-rtl-flip");
        cut.Find(".rdp-button_next svg").GetAttribute("class").Should().NotContain("cn-rtl-flip");
    }

    [Test]
    public async Task Calendar_and_pagination_refresh_when_shared_localizer_changes()
    {
        var localizer = Services.GetRequiredService<QuarkLocalizer>();
        var calendar = Render<Calendar>(p => p.Add(c => c.DisplayMonth, new DateOnly(2026, 4, 1)).Add(c => c.CaptionLayout, "dropdown"));
        var pagination = Render<PaginationNext>();
        localizer.SetTranslations("es", new Dictionary<string, string> { ["ChooseMonth"] = "Elegir mes", ["Next"] = "Siguiente", ["NextPage"] = "Página siguiente" });
        await calendar.InvokeAsync(() => localizer.SetCulture(CultureInfo.GetCultureInfo("es-ES")));
        calendar.Find("select.rdp-months_dropdown").GetAttribute("aria-label").Should().Be("Elegir mes");
        calendar.Find("select.rdp-months_dropdown option[value='3']").TextContent.Should().Be("abr");
        pagination.Find("button").GetAttribute("aria-label").Should().Be("Página siguiente");
        pagination.Markup.Should().Contain("Siguiente");
    }
}
