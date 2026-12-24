using AwesomeAssertions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Quark.Suite.Demo.Pages;
using System.Linq;

namespace Soenneker.Quark.Suite.Tests;

public sealed partial class RenderedShadcnParityTests
{
    [Test]
    public void Category_navigation_refreshes_the_existing_gallery()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/charts/area");
        var cut = Render<ChartGallery>();

        foreach (var category in new[] { "Bar", "Line", "Pie", "Radar", "Radial", "Area" })
        {
            var link = cut.FindAll(".chart-gallery-sidebar a").Single(element => element.TextContent == category);
            navigation.NavigateTo(link.GetAttribute("href")!);
            cut.WaitForAssertion(() =>
            {
                cut.Find("#chart-heading").TextContent.Should().Be($"{category} Chart");
                cut.Find(".chart-gallery-sidebar [aria-current='page']").TextContent.Should().Be(category);
                navigation.Uri.Should().EndWith($"/charts/{category.ToLowerInvariant()}");
                cut.Find(".chart-gallery-grid h3").TextContent.Should().Be($"{category} Chart - Default");
            });
        }

        cut.Find("select[aria-label='Chart type']").Change("Pie");
        cut.WaitForAssertion(() => cut.Find("#chart-heading").TextContent.Should().Be("Pie Chart"));

        navigation.NavigateTo("/charts/bar");
        cut.WaitForAssertion(() => cut.Find(".chart-gallery-sidebar [aria-current='page']").TextContent.Should().Be("Bar"));

        navigation.NavigateTo("/charts");
        cut.WaitForAssertion(() => cut.Find("#chart-heading").TextContent.Should().Be("Area Chart"));

        cut.Find("select[aria-label='Chart date range']").Change("7");
        cut.WaitForAssertion(() => cut.Find(".chart-gallery-featured p").TextContent.Should().Contain("7 days"));
        cut.FindAll("button").Single(element => element.TextContent == "View Code").Click();
        cut.Find("pre code").TextContent.Should().Contain("ChartType.Area");
        cut.FindAll("button").Single(element => element.TextContent == "Hide Code").Click();
        cut.FindAll("pre").Should().BeEmpty();
    }

    [Test]
    public void Analysis_gallery_renders_every_new_route_and_linked_brush()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/charts/histogram");
        var cut = Render<ChartGallery>();
        foreach (string route in new[] { "histogram", "violin", "ecdf", "parallelcoordinates", "contour", "rangebar", "tornado" })
        {
            navigation.NavigateTo("/charts/" + route);
            cut.WaitForAssertion(() =>
            {
                cut.Find(".chart-gallery-sidebar [aria-current=page]").GetAttribute("href").Should().EndWith(route);
                cut.FindAll("[data-slot=chart-analysis-mark]").Should().NotBeEmpty();
            });
        }

        navigation.NavigateTo("/charts/rangearea");
        cut.WaitForAssertion(() => cut.Find("[data-slot=chart-range-area]").GetAttribute("d").Should().EndWith("Z"));
        cut.FindAll("[data-slot=chart-reference]").Should().HaveCount(2);
        navigation.NavigateTo("/charts/linked");
        cut.WaitForAssertion(() => cut.FindAll("[data-slot=chart-error-bars]").Should().ContainSingle());
        var hits = cut.FindAll("[data-slot=chart-range-hit-area]");
        hits.Should().HaveCount(12);
        hits[1].PointerEnter();
        cut.FindAll(".quark-chart-cursor").Should().HaveCount(2);
        hits[1].PointerDown();
        hits[3].PointerEnter();
        hits[3].PointerUp();
        cut.WaitForAssertion(() => cut.FindAll("[data-slot=chart-range-hit-area]").Should().HaveCount(6));
        cut.FindAll("button").First(b => b.TextContent == "Reset zoom").Click();
        cut.WaitForAssertion(() => cut.FindAll("[data-slot=chart-range-hit-area]").Should().HaveCount(12));
    }
}
