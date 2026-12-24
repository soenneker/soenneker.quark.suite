using System.Collections.Generic;
using AwesomeAssertions;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Soenneker.Quark.Suite.Tests;

public sealed partial class RenderedShadcnParityTests
{
    [Test]
    public void Div_replaces_and_clears_optional_events_and_attributes()
    {
        int calls = 0;
        var cut = Render<Div>(p => p.Add(c => c.OnDoubleClick, () => calls++)
            .Add(c => c.Class, "idle").Add(c => c.Attributes, new Dictionary<string, object> { ["title"] = "before" }));
        cut.Find("div").TriggerEvent("ondblclick", new MouseEventArgs());
        calls.Should().Be(1);
        cut.Render(p => p.Add(c => c.OnDoubleClick, () => calls += 10)
            .Add(c => c.Class, "active").Add(c => c.Attributes, new Dictionary<string, object>()));
        cut.Find("div.active").TriggerEvent("ondblclick", new MouseEventArgs());
        calls.Should().Be(11);
        cut.Find("div").HasAttribute("title").Should().BeFalse();
        cut.Render(p => p.Add(c => c.OnDoubleClick, default(Microsoft.AspNetCore.Components.EventCallback<MouseEventArgs>)));
        cut.Instance.OnDoubleClick.HasDelegate.Should().BeFalse();
    }

    [Test]
    public void Container_uses_centered_shadcn_style_wrapper_defaults()
    {
        var cut = Render<Container>(parameters => parameters.Add(p => p.ChildContent, "Content"));
        var element = cut.Find("[data-slot='container']");
        var classes = element.GetAttribute("class")!;

        classes.Should().Contain("mx-auto");
        classes.Should().Contain("w-full");
        classes.Should().Contain("max-w-7xl");
        classes.Should().Contain("px-4");
        classes.Should().Contain("md:px-6");
        classes.Should().Contain("lg:px-8");
    }

    [Test]
    public void Grid_and_grid_item_emit_builder_backed_layout_classes()
    {
        var grid = Render<Grid>(parameters => parameters
            .Add(p => p.Columns, GridCols.Is1.OnMd.Is3)
            .Add(p => p.Rows, GridRows.Is2)
            .Add(p => p.Gap, Gap.Is4)
            .Add(p => p.ChildContent, "Grid"));
        var item = Render<GridItem>(parameters => parameters
            .Add(p => p.ColumnSpan, ColumnSpan.Is1.OnMd.Is2)
            .Add(p => p.RowSpan, RowSpan.Is2)
            .Add(p => p.ChildContent, "Item"));

        var gridClasses = grid.Find("[data-slot='grid']").GetAttribute("class")!;
        var itemElement = item.Find("[data-slot='grid-item']");
        var itemClasses = itemElement.GetAttribute("class")!;

        gridClasses.Should().Contain("grid");
        gridClasses.Should().Contain("grid-cols-1");
        gridClasses.Should().Contain("md:grid-cols-3");
        gridClasses.Should().Contain("grid-rows-2");
        gridClasses.Should().Contain("gap-4");
        itemClasses.Should().Contain("col-span-1");
        itemClasses.Should().Contain("md:col-span-2");
        itemClasses.Should().Contain("row-span-2");
    }

    [Test]
    public void Stack_uses_builder_backed_flex_direction_and_wrap_overrides()
    {
        var vertical = Render<Stack>(parameters => parameters
            .Add(p => p.Gap, Gap.Is3)
            .Add(p => p.ChildContent, "Vertical"));
        var horizontal = Render<Stack>(parameters => parameters
            .Add(p => p.Orientation, StackOrientation.Horizontal)
            .Add(p => p.Inline, true)
            .Add(p => p.FlexWrap, FlexWrap.Wrap)
            .Add(p => p.ChildContent, "Horizontal"));

        var verticalClasses = vertical.Find("[data-slot='stack']").GetAttribute("class")!;
        var horizontalClasses = horizontal.Find("[data-slot='stack']").GetAttribute("class")!;

        verticalClasses.Should().Contain("flex");
        verticalClasses.Should().Contain("flex-col");
        verticalClasses.Should().Contain("gap-3");
        horizontalClasses.Should().Contain("inline-flex");
        horizontalClasses.Split(' ').Should().NotContain("flex");
        horizontalClasses.Should().Contain("flex-row");
        horizontalClasses.Should().Contain("flex-wrap");
    }

    [Test]
    public void DirectionProvider_cascades_direction_without_emitting_a_wrapper()
    {
        var direction = Render<DirectionProvider>(parameters => parameters
            .Add(p => p.Dir, "RTL")
            .AddChildContent<RadioGroup>(group => group
                .Add(p => p.ChildContent, "RTL")));

        direction.FindAll("[data-slot='direction-provider']").Should().BeEmpty();
        direction.Find("[data-slot='radio-group']").GetAttribute("dir").Should().Be("rtl");
    }

    [Test]
    public void OverlayContainer_emits_expected_layout_contract()
    {
        var overlay = Render<OverlayContainer>(parameters => parameters.Add(p => p.ChildContent, "Overlay"));

        var overlayClasses = overlay.Find("[data-slot='overlay-container']").GetAttribute("class")!;

        overlayClasses.Should().Contain("relative");
    }

    [Test]
    public void Div_invokes_on_click_callback()
    {
        MouseEventArgs? received = null;
        var cut = Render<Div>(parameters => parameters
            .Add(p => p.OnClick, args => received = args)
            .Add(p => p.ChildContent, "Clickable"));

        cut.Find("div[data-slot='div']").Click();

        received.Should().NotBeNull();
    }

    [Test]
    public void Semantic_structure_primitives_render_native_elements()
    {
        var aside = Render<Aside>(parameters => parameters.Add(p => p.ChildContent, "Aside"));
        var nav = Render<Nav>(parameters => parameters.Add(p => p.ChildContent, "Nav"));

        aside.Find("aside[data-slot='aside']").TextContent.Should().Be("Aside");
        nav.Find("nav[data-slot='nav']").TextContent.Should().Be("Nav");
    }

    [Test]
    public void Aside_preserves_explicit_data_slot()
    {
        var cut = Render<Aside>(parameters => parameters
            .Add(p => p.Attributes, new Dictionary<string, object>
            {
                ["data-slot"] = "docs-on-this-page"
            })
            .Add(p => p.ChildContent, "Docs"));

        cut.Find("aside[data-slot='docs-on-this-page']").TextContent.Should().Be("Docs");
    }
}
